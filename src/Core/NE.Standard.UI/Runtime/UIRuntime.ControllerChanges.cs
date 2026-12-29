using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Recursive;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    private void AppendControllerChangeNoLock(RecursiveChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        switch (change.Kind)
        {
            case RecursiveChangeKind.Set:
                AppendSetUpdatesNoLock(change.Path);
                AppendSwappedCollectionUpdatesNoLock(change.Path);
                AppendPageStateNoLock(change.Path);
                break;

            case RecursiveChangeKind.Reset:
                AppendCollectionResetUpdateNoLock(change);
                break;

            case RecursiveChangeKind.Replace:
                RemoveReplacedItemPendingUpdatesNoLock(change);
                if (AppendCollectionUpdateNoLock(change, CollectionUpdateAction.Replace))
                    AppendInsertedItemCollectionsNoLock(change);
                break;

            case RecursiveChangeKind.Add:
                if (AppendCollectionUpdateNoLock(change, CollectionUpdateAction.Insert))
                    AppendInsertedItemCollectionsNoLock(change);
                break;

            case RecursiveChangeKind.Remove:
                _ = AppendCollectionUpdateNoLock(change, CollectionUpdateAction.Remove);
                break;

            case RecursiveChangeKind.Move:
                _ = AppendCollectionUpdateNoLock(change, CollectionUpdateAction.Move);
                break;

            default:
                throw new UnreachableException();
        }
    }

    /// <summary>
    /// New rows may carry nested collections of their own — a message's attachments — which reach the client as their own
    /// inserts, keyed by the row; without them the row's nested host stays empty.
    /// </summary>
    private void AppendInsertedItemCollectionsNoLock(RecursiveChange change)
    {
        // Every row of one change shares its path template — only the key differs — so whether anything is bound under a row is
        // asked once; a window of plain rows then costs no path and no template per row.
        var asked = false;

        for (var i = 0; i < change.Count; i++)
        {
            var key = GetItemKey(change, i, old: false);

            if (key is null)
                continue;

            RecursivePath itemPath = change.Path.AppendKey(key);

            if (!asked)
            {
                if (!AppendDescendantCollectionUpdatesNoLock(itemPath))
                    return;

                asked = true;
                continue;
            }

            _ = AppendDescendantCollectionUpdatesNoLock(itemPath);
        }
    }

    /// <summary>
    /// Every bound collection under an item's path, sent whole; a collection under one of those rows is reached the same way.
    /// </summary>
    private bool AppendDescendantCollectionUpdatesNoLock(RecursivePath path)
    {
        if (!View.Bindings.TryGetControllerDescendantCollections(path, out IReadOnlyList<CompiledUIBinding> bindings, out var baseParameters))
            return false;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            // A collection two rows down wants two keys; it is reached from its own row below, not from here.
            if (!TryAddressPush(binding, baseParameters, out var dynamicParameters))
                continue;

            RecursivePath materializedPath = View.Bindings.MaterializePath(binding, baseParameters);

            ApplyConfiguredSourceLimitNoLock(binding, materializedPath);
            AppendWholeCollectionNoLock(binding, materializedPath, dynamicParameters);
        }

        return true;
    }

    /// <summary>
    /// Sends one bound collection whole — a reset, then its rows — and each row's own collections after it, which the row's insert
    /// does not carry: without them a nested host stays empty.
    /// </summary>
    private void AppendWholeCollectionNoLock(CompiledUIBinding binding, RecursivePath path, object?[] dynamicParameters)
    {
        UIComponentAddress component = new(binding.Address.Component.Id, dynamicParameters);

        // Always sent, not only the first time: a row drawn again later in the round withdraws what was queued under it.
        _ = _wholeLists.Add(component);
        _ = _premarkedWholeLists.Remove(component);

        // Every row is drawn anew: a refusal one showed is gone with it.
        ForgetRejectionsInRowsNoLock(binding.Address.Component.Id, dynamicParameters, rowKey: null);

        AddPendingUpdateNoLock(new ServerCollectionChangeUIUpdate
        {
            Action = CollectionUpdateAction.Reset,
            Component = component,
            Items = []
        });

        if (!TryBuildCollectionItems(path, binding, out ServerCollectionItemChange[] items) || items.Length == 0)
            return;

        AddPendingUpdateNoLock(new ServerCollectionChangeUIUpdate
        {
            Action = CollectionUpdateAction.Insert,
            Component = component,
            Items = items
        });

        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].Key is string key)
                _ = AppendDescendantCollectionUpdatesNoLock(path.AppendKey(key));
        }
    }

    /// <summary>
    /// Whether the collection host an update addresses is on the page: the row it sits in wears the template variant it belongs to.
    /// </summary>
    /// <remarks>
    /// Read on every nested collection's update and attach, so a host standing in no template of a host that names variants — where
    /// every row wears its template — answers from one set lookup, without its path built or a row read.
    /// </remarks>
    private bool IsStampedFor(UIComponentAddress component)
    {
        if (component.DynamicParameters.Length == 0 || !InVariantTemplates.Contains(component.Id) || !View.Bindings.TryGetCollection(component.Id, out CompiledUIBinding? binding))
            return true;

        // Each row the host stands in ends at a key or an index of its path, the innermost last; what follows names the collection.
        RecursivePath path = View.Bindings.MaterializePath(binding, CompiledUIBindingParameterResolver.Build(binding.Parameters, NonNullParameters(component.DynamicParameters)));
        var rows = 0;

        for (var i = 0; i < path.Count; i++)
        {
            if (path[i].Kind is PathSegmentKind.Key or PathSegmentKind.Index)
                rows++;
        }

        return rows == 0 || IsStampedForRows(component.Id, path, rows);
    }

    /// <summary>The components of this runtime's view that stand in a template of a host naming variants (<see cref="StandsInVariantTemplates"/>).</summary>
    private FrozenSet<UIComponentId> InVariantTemplates => field ??= VariantTemplateComponents.GetValue(View, static view => FindInVariantTemplates(view.Graph));

    // Once per compiled view, shared by its runtimes.
    private static readonly ConditionalWeakTable<CompiledView, FrozenSet<UIComponentId>> VariantTemplateComponents = [];

    private static FrozenSet<UIComponentId> FindInVariantTemplates(UIComponentGraph graph)
    {
        HashSet<UIComponentId> found = [];

        foreach (UIComponentNode node in graph.All)
        {
            if (StandsInVariantTemplates(graph, node))
                _ = found.Add(node.ComponentId);
        }

        return found.ToFrozenSet();
    }

    /// <summary>
    /// Whether a component stands in a row template of a host with template variants: the only place a row may wear another template
    /// than the one the component is in — a variant in place of the default, or another variant.
    /// </summary>
    private static bool StandsInVariantTemplates(UIComponentGraph graph, UIComponentNode node)
    {
        while (node.ParentId is UIComponentId parentId && graph.TryGet(parentId, out UIComponentNode? parent))
        {
            if (TryGetTemplateSlot(parent, node.ComponentId, out _) && graph.GetSlots(parent.ComponentId, UIComponentSlotKind.TemplateVariant).Count > 0)
                return true;

            node = parent;
        }

        return false;
    }

    private static bool TryGetTemplateSlot(UIComponentNode parent, UIComponentId rootId, [NotNullWhen(true)] out UIComponentSlot? found)
    {
        foreach (UIComponentSlot slot in parent.Slots)
        {
            if (slot.RootComponentId == rootId && slot.Kind is UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant)
            {
                found = slot;
                return true;
            }
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Whether every template the component stands in is worn by its row, from the innermost out: a submenu of a menu entry is on the
    /// page only if its entry wears the submenu and the row holding that menu wears the variant the menu is in.
    /// </summary>
    private bool IsStampedForRows(UIComponentId componentId, RecursivePath path, int rows)
    {
        UIComponentGraph graph = View.Graph;

        if (!graph.TryGet(componentId, out UIComponentNode? node))
            return true;

        while (rows > 0 && node.ParentId is UIComponentId parentId)
        {
            if (!graph.TryGet(parentId, out UIComponentNode? parent))
                return true;

            if (TryGetTemplateSlot(parent, node.ComponentId, out UIComponentSlot? slot))
            {
                if (!WearsSlot(parent, slot, TryGetControllerValue(RowPath(path, rows))))
                    return false;

                rows--;
            }

            node = parent;
        }

        // A template past the path's rows is an author-declared list's, whose rows the path does not name.
        return true;
    }

    /// <summary>The path up to the end of its <paramref name="row"/>-th row, counting keys and indexes from the outermost.</summary>
    private static RecursivePath RowPath(RecursivePath path, int row)
    {
        var seen = 0;

        for (var i = 0; i < path.Count; i++)
        {
            if (path[i].Kind is PathSegmentKind.Key or PathSegmentKind.Index && ++seen == row)
                return path.Take(i + 1);
        }

        return path;
    }

    // On every queued collection update: the address's own array is handed over as it is, and copied only when a null needs a stand-in.
    private static object[] NonNullParameters(object?[] parameters)
    {
        var hasNull = false;

        for (var i = 0; i < parameters.Length && !hasNull; i++)
            hasNull = parameters[i] is null;

        if (!hasNull)
            return parameters!;

        var copy = new object[parameters.Length];

        for (var i = 0; i < copy.Length; i++)
            copy[i] = parameters[i] ?? string.Empty;

        return copy;
    }

    /// <summary>
    /// Whether a row wears one of its host's template slots: its own key's variant, else the host's fallback, else the default. A
    /// variant the key property could never name (a menu's <c>Submenu</c>) is worn by every row, and so is every variant of a host that
    /// names none per row — a table's columns and its row.
    /// </summary>
    private bool WearsSlot(UIComponentNode host, UIComponentSlot slot, object? item)
    {
        if (slot.Kind == UIComponentSlotKind.TemplateVariant && slot.Key == MenuComponent.SubmenuTemplateKey)
            return true;

        // A composite's slot is worn by the item's kind: "node:folder" by a folder, "node" by any row naming no typed variant;
        // TemplateKeyProperty says nothing about these.
        if (slot.Kind == UIComponentSlotKind.TemplateVariant && slot.KeyProperty is not null && slot.Key is not null)
            return WearsCompositeSlot(host.ComponentId, item, slot.Key, slot.KeyProperty);

        var keyProperty = View.State.GetStaticString(host.ComponentId, ITemplatedComponent.TemplateKeyPropertyProperty);
        var fallbackKey = View.State.GetStaticString(host.ComponentId, ITemplatedComponent.FallbackTemplateKeyProperty);

        // With no key and no fallback a row wears no variant in place of the default, so a variant is a slot drawn beside it.
        if (slot.Kind == UIComponentSlotKind.TemplateVariant && keyProperty is null && fallbackKey is null)
            return true;

        var worn = ItemTemplateSelection.ResolveVariant(View.Graph, host.ComponentId, keyProperty, fallbackKey, item);

        return slot.Kind == UIComponentSlotKind.TemplateVariant
            ? string.Equals(slot.Key, worn, StringComparison.Ordinal) || !ItemTemplateSelection.CouldName(item, keyProperty, slot.Key)
            : worn is null;
    }

    /// <summary>Whether a row wears a composite's slot: the one its kind names (<c>node:folder</c>), else the slot itself (<c>node</c>).</summary>
    private bool WearsCompositeSlot(UIComponentId hostId, object? item, string slotKey, string keyProperty)
    {
        var colon = slotKey.IndexOf(':', StringComparison.Ordinal);
        var baseKey = colon < 0 ? slotKey : slotKey[..colon];

        return string.Equals(slotKey, ItemTemplateSelection.ResolveCompositeVariant(View.Graph, hostId, baseKey, keyProperty, item), StringComparison.Ordinal);
    }

    /// <summary>
    /// Re-sends every bound collection a <c>Set</c> replaced: one bound at the path itself (a list assigned anew), and one under it (a
    /// list inside an object assigned anew), each as a reset followed by its rows and their own lists.
    /// </summary>
    /// <remarks>
    /// Needed because <see cref="RecursiveChangeKind.Reset"/> fires only from inside a collection, not when the instance is <c>Set</c>.
    /// </remarks>
    private void AppendSwappedCollectionUpdatesNoLock(RecursivePath path)
    {
        if (_pendingFullResync)
            return;

        if (View.Bindings.TryGetControllerCollections(path, out IReadOnlyList<CompiledUIBinding> bindings, out var materializedParameters))
        {
            for (var i = 0; i < bindings.Count; i++)
            {
                CompiledUIBinding binding = bindings[i];

                if (!TryAddressPush(binding, materializedParameters, out var dynamicParameters))
                    continue;

                AppendWholeCollectionNoLock(binding, path, dynamicParameters);
            }
        }

        _ = AppendDescendantCollectionUpdatesNoLock(path);
    }

    private void DrainControllerChangesNoLock()
    {
        _changeBuffer.Clear();

        _ = Controller.DrainChanges(_changeBuffer);

        AppendControllerChangesNoLock();

        _changeBuffer.Clear();
    }

    private void AppendControllerChangesNoLock()
    {
        if (Interlocked.Exchange(ref _fullResyncRequested, 0) == 1)
        {
            AppendFullResyncNoLock();
            return;
        }

        if (_pendingFullResync)
        {
            _heldValues.Clear();
            return;
        }

        if (_changeBuffer.Count == 0)
        {
            // An async source write mutates outside _stateLock, so an interleaved turn may have drained its change into
            // _pendingUpdates before HoldWrittenValueNoLock ran; mark any matching queued update and clear the rest.
            MarkHeldValuesNoLock();
            return;
        }

        _wholeLists.Clear();
        _premarkedWholeLists.Clear();

        try
        {
            RecursiveChange[] changes = CompactControllerChangesNoLock();

            for (var i = 0; i < changes.Length; i++)
                AppendControllerChangeNoLock(changes[i]);
        }
        finally
        {
            _wholeLists.Clear();
            _premarkedWholeLists.Clear();
        }

        MarkHeldValuesNoLock();
    }

    // The paths of the Sets a compaction has kept so far, from the newest; empty between compactions.
    private readonly HashSet<PathPrefix> _coveringPaths = [with(PathPrefixComparer.Instance)];
    private readonly Dictionary<PathPrefix, BulkCollectionStats> _bulkCollections = [with(PathPrefixComparer.Instance)];
    private readonly Dictionary<PathPrefix, int> _collapsedWholePrefixes = [with(PathPrefixComparer.Instance)];
    private Dictionary<(UIComponentId HostId, PathPrefix Prefix), int>? _multiHostRowUpdates;
    private HashSet<(UIComponentId HostId, PathPrefix RowPrefix)>? _bulkReplacedRows;

    /// <summary>
    /// The round's changes without the ones a later <c>Set</c> or <c>Reset</c> supersedes — of the same path, or of one above it — in
    /// their order. Past <see cref="CrowdedHostUpdates"/>, pre-marks crowded and reset bound hosts into <c>_premarkedWholeLists</c> and
    /// drops superseded per-row writes and intermediate removals without reordering non-crowded partial batches.
    /// </summary>
    private RecursiveChange[] CompactControllerChangesNoLock()
    {
        var count = _changeBuffer.Count;

        if (count <= 1)
            return [.. _changeBuffer];

        var bulk = count > CrowdedHostUpdates;
        RecursiveChange[] kept = new RecursiveChange[count];
        var first = kept.Length;
        var coversRoot = false;
        var coveringLengthMask = 0UL;
        var hasLongCoveringPath = false;
        RecursivePath? lastScalarSetPath = null;
        PathSegment? earlyCollapsedTopSegment = null;

        try
        {
            for (var i = count - 1; i >= 0; i--)
            {
                RecursiveChange change = _changeBuffer[i];

                ArgumentNullException.ThrowIfNull(change);

                if (coversRoot)
                    continue;

                if (earlyCollapsedTopSegment is PathSegment collapsedTop && change.IsTopCollectionOrRowChange(collapsedTop))
                    continue;

                RecursivePath path = change.Path;

                if (lastScalarSetPath is not null && SameScalarPath(lastScalarSetPath, path))
                    continue;

                if (IsCoveredNoLock(path, coveringLengthMask, hasLongCoveringPath))
                    continue;

                var slot = --first;
                kept[slot] = change;

                // A change a later Set covers needs no entry: what it would cover, the later Set covers too.
                if (change.Kind == RecursiveChangeKind.Set)
                {
                    var pathLength = path.Count;

                    if (pathLength == 0)
                    {
                        coversRoot = true;
                    }
                    else
                    {
                        if (pathLength <= 2 && IsPurePropertyPath(path))
                            lastScalarSetPath = path;

                        _ = _coveringPaths.Add(new PathPrefix(path, pathLength));

                        if (pathLength < 64)
                            coveringLengthMask |= 1UL << pathLength;
                        else
                            hasLongCoveringPath = true;
                    }
                }

                if (bulk)
                    RecordBulkActivityNoLock(change, slot, ref earlyCollapsedTopSegment);
            }

            if (bulk && _bulkCollections.Count > 0)
                first = CollapseBulkCollectionsNoLock(kept, first);
        }
        finally
        {
            _coveringPaths.Clear();
            _bulkCollections.Clear();
            _collapsedWholePrefixes.Clear();
            _multiHostRowUpdates?.Clear();
            _bulkReplacedRows?.Clear();
        }

        return first == 0 ? kept : kept[first..];
    }

    private static bool IsPurePropertyPath(RecursivePath path)
    {
        for (var i = 0; i < path.Count; i++)
        {
            if (path[i].Kind != PathSegmentKind.Property)
                return false;
        }

        return true;
    }

    private static bool SameScalarPath(RecursivePath left, RecursivePath right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left.Count != right.Count)
            return false;

        for (var i = 0; i < left.Count; i++)
        {
            if (!left[i].Equals(right[i]))
                return false;
        }

        return true;
    }

    /// <summary>Whether a kept Set or Reset stands at the path or above it.</summary>
    private bool IsCoveredNoLock(RecursivePath path, ulong coveringLengthMask, bool hasLongCoveringPath)
    {
        if (_coveringPaths.Count == 0)
            return false;

        var pathCount = path.Count;

        if (pathCount < 64)
        {
            var relevantMask = pathCount == 63 ? ~1UL : ((1UL << (pathCount + 1)) - 1UL) & ~1UL;

            if ((coveringLengthMask & relevantMask) == 0)
                return false;

            for (var length = pathCount; length >= 1; length--)
            {
                if ((coveringLengthMask & (1UL << length)) != 0 && _coveringPaths.Contains(new PathPrefix(path, length)))
                    return true;
            }

            return false;
        }

        if (!hasLongCoveringPath && coveringLengthMask == 0)
            return false;

        for (var length = pathCount; length >= 1; length--)
        {
            if ((length >= 64 ? hasLongCoveringPath : (coveringLengthMask & (1UL << length)) != 0)
                && _coveringPaths.Contains(new PathPrefix(path, length)))
            {
                return true;
            }
        }

        return false;
    }

    private void RecordBulkActivityNoLock(RecursiveChange change, int keptSlot, ref PathSegment? earlyCollapsedTopSegment)
    {
        RecursivePath path = change.Path;

        if (change.Kind != RecursiveChangeKind.Set)
        {
            PathPrefix prefix = new(path, path.Count);

            if (!_bulkCollections.TryGetValue(prefix, out BulkCollectionStats stats))
                stats = new BulkCollectionStats { CollectionPath = path, NewestCollectionKeptSlot = keptSlot };
            else
                stats.CollectionPath ??= path;

            if (stats.NewestCollectionKeptSlot < 0)
                stats.NewestCollectionKeptSlot = keptSlot;

            // Only collection ops chronologically ahead of a later Remove/Replace stood in the queue when WithdrawRowsNoLock ran.
            if (stats.HasRemoval)
                stats.PreRemovalCollectionChanges++;

            if (change.Kind == RecursiveChangeKind.Reset)
                stats.HasReset = true;
            else if (change.Kind is RecursiveChangeKind.Remove or RecursiveChangeKind.Replace)
                stats.HasRemoval = true;

            _bulkCollections[prefix] = stats;

            if (earlyCollapsedTopSegment is null
                && path.Count == 1
                && (stats.HasReset || (stats.HasRemoval && stats.PreRemovalCollectionChanges > CrowdedHostUpdates))
                && CanEarlyCollapseTopCollectionNoLock(path, stats.HasReset, stats.PreRemovalCollectionChanges))
            {
                earlyCollapsedTopSegment = path[0];
            }

            return;
        }

        // Row property Set: credit only collections that already saw a chronologically later Remove/Replace (and have not already Reset).
        if (path.Count < 3 || _bulkCollections.Count == 0)
            return;

        var peekedBindings = false;
        IReadOnlyList<CompiledUIBinding> exactBindings = [];
        IReadOnlyList<CompiledUIBinding> descendantBindings = [];

        for (var seg = path.Count - 2; seg >= 1; seg--)
        {
            if (path[seg].Kind is not (PathSegmentKind.Key or PathSegmentKind.Index))
                continue;

            PathPrefix prefix = new(path, seg);

            if (!_bulkCollections.TryGetValue(prefix, out BulkCollectionStats stats) || !stats.HasRemoval || stats.HasReset)
                continue;

            RecursivePath collectionPath = stats.CollectionPath ?? path.Take(seg);

            if (!View.Bindings.TryPeekControllerCollections(collectionPath, out IReadOnlyList<CompiledUIBinding> hosts) || hosts.Count == 0)
                continue;

            if (!peekedBindings)
            {
                peekedBindings = true;
                _ = View.Bindings.TryPeekControllerProperties(path, out exactBindings);
                _ = View.Bindings.TryPeekControllerDescendantProperties(path, out descendantBindings);
            }

            if (hosts.Count == 1)
            {
                var pushed = CountHostRowUpdatesNoLock(hosts[0].Address.Component.Id, path, seg, exactBindings, descendantBindings);

                if (pushed > 0)
                {
                    stats.PreRemovalRowUpdates += pushed;
                    _bulkCollections[prefix] = stats;
                }

                continue;
            }

            for (var h = 0; h < hosts.Count; h++)
            {
                UIComponentId hostId = hosts[h].Address.Component.Id;
                var pushed = CountHostRowUpdatesNoLock(hostId, path, seg, exactBindings, descendantBindings);

                if (pushed <= 0)
                    continue;

                Dictionary<(UIComponentId HostId, PathPrefix Prefix), int> perHost = _multiHostRowUpdates ??= [with(MultiHostRowKeyComparer.Instance)];
                (UIComponentId HostId, PathPrefix Prefix) key = (hostId, prefix);
                _ = perHost.TryGetValue(key, out var existing);
                perHost[key] = existing + pushed;
            }
        }
    }

    private bool CanEarlyCollapseTopCollectionNoLock(RecursivePath collectionPath, bool hasReset, int preRemovalCollectionChanges)
    {
        if (HasWindowRuleUnderRowsNoLock(collectionPath)
            || !View.Bindings.TryGetControllerCollections(collectionPath, out IReadOnlyList<CompiledUIBinding> collectionBindings, out var materializedParameters))
        {
            return false;
        }

        var addressed = 0;
        int? rowCount = null;

        for (var i = 0; i < collectionBindings.Count; i++)
        {
            if (!TryAddressPush(collectionBindings[i], materializedParameters, out _))
                continue;

            addressed++;

            if (!hasReset)
            {
                rowCount ??= CountRows(collectionPath);

                if (preRemovalCollectionChanges <= rowCount.Value)
                    return false;
            }
        }

        return addressed > 0
            && addressed == collectionBindings.Count
            && !HasRowBindingsOutsideWholeHostsNoLock(collectionPath, collectionBindings);
    }

    private bool HasWindowRuleUnderRowsNoLock(RecursivePath collectionPath)
    {
        List<WindowedRuleHost> hosts = GetWindowedRuleHostsNoLock();

        if (hosts.Count == 0)
            return false;

        for (var i = 0; i < hosts.Count; i++)
        {
            WindowedRuleHost host = hosts[i];

            if (host.ItemsViewPath is { } itemsViewPath && IsRowDescendantPath(collectionPath, itemsViewPath))
                return true;

            for (var j = 0; j < host.RulePaths.Length; j++)
            {
                if (IsRowDescendantPath(collectionPath, host.RulePaths[j]))
                    return true;
            }
        }

        return false;
    }

    private static bool IsRowDescendantPath(RecursivePath collectionPath, RecursivePath candidate)
        => candidate.Count > collectionPath.Count
            && candidate[collectionPath.Count].Kind is PathSegmentKind.Key or PathSegmentKind.Index
            && IsSameOrDescendantPath(collectionPath, candidate);

    private static bool IsSameOrDescendantPath(RecursivePath ancestor, RecursivePath candidate)
    {
        if (candidate.Count < ancestor.Count)
            return false;

        for (var i = 0; i < ancestor.Count; i++)
        {
            if (!ancestor[i].Equals(candidate[i]))
                return false;
        }

        return true;
    }

    private bool HasRowBindingsOutsideWholeHostsNoLock(RecursivePath collectionPath, IReadOnlyList<CompiledUIBinding> wholeHosts)
    {
        if (View.Bindings.TryPeekControllerDescendantProperties(collectionPath, out IReadOnlyList<CompiledUIBinding> properties))
        {
            for (var i = 0; i < properties.Count; i++)
            {
                CompiledUIBinding binding = properties[i];

                if (binding.Mode != Primitives.Binding.UIBindingMode.OneWayToSource && !IsRowBindingInsideWholeHosts(collectionPath.Count, binding, wholeHosts))
                    return true;
            }
        }

        if (View.Bindings.TryPeekControllerDescendantCollections(collectionPath, out IReadOnlyList<CompiledUIBinding> collections))
        {
            for (var i = 0; i < collections.Count; i++)
            {
                if (!IsRowBindingInsideWholeHosts(collectionPath.Count, collections[i], wholeHosts))
                    return true;
            }
        }

        return false;
    }

    private bool IsRowBindingInsideWholeHosts(int collectionSegmentCount, CompiledUIBinding binding, IReadOnlyList<CompiledUIBinding> wholeHosts)
    {
        RecursivePathTemplate parsed = View.Templates.GetRequired(binding.TemplateId).Parsed;

        if (parsed.Parts.Length <= collectionSegmentCount || !parsed.Parts[collectionSegmentCount].IsParameter)
            return true;

        var targetSlot = 0;

        for (var i = 0; i < collectionSegmentCount; i++)
        {
            if (parsed.Parts[i].IsParameter)
                targetSlot++;
        }

        CompiledUIBindingParameter? rowParameter = null;
        var currentSlot = 0;

        for (var i = 0; i < binding.Parameters.Length; i++)
        {
            CompiledUIBindingParameter parameter = binding.Parameters[i];

            if (parameter.Kind == CompiledUIBindingParameterKind.Scope)
                continue;

            if (currentSlot == targetSlot)
            {
                rowParameter = parameter;
                break;
            }

            currentSlot++;
        }

        if (rowParameter is not { Kind: CompiledUIBindingParameterKind.Dynamic, ComponentId: { IsEmpty: false } scopeRootId }
            || !View.Graph.TryGet(scopeRootId, out UIComponentNode? scopeRoot)
            || scopeRoot.ParentId is not UIComponentId rowHostId)
        {
            return false;
        }

        for (var i = 0; i < wholeHosts.Count; i++)
        {
            UIComponentId hostId = wholeHosts[i].Address.Component.Id;

            if (hostId.Equals(rowHostId) && IsComponentInside(binding.Address.Component.Id, hostId))
                return true;
        }

        return false;
    }

    private int CountHostRowUpdatesNoLock(UIComponentId hostId, RecursivePath path, int rowSegmentIndex, IReadOnlyList<CompiledUIBinding> exactBindings, IReadOnlyList<CompiledUIBinding> descendantBindings)
    {
        if (TriggersUnboundItemReplaceForHostNoLock(hostId, path, rowSegmentIndex))
        {
            HashSet<(UIComponentId HostId, PathPrefix RowPrefix)> replacedRows = _bulkReplacedRows ??= [with(MultiHostRowKeyComparer.Instance)];
            return replacedRows.Add((hostId, new PathPrefix(path, rowSegmentIndex + 1))) ? 1 : 0;
        }

        return CountPushableBindingsInsideHost(hostId, exactBindings) + CountPushableBindingsInsideHost(hostId, descendantBindings);
    }

    private bool TriggersUnboundItemReplaceForHostNoLock(UIComponentId hostId, RecursivePath path, int rowSegmentIndex)
    {
        if (path[^1].Kind != PathSegmentKind.Property)
            return false;

        var own = rowSegmentIndex == path.Count - 2;

        return IsTemplateKeyProperty(hostId, path, rowSegmentIndex + 1)
            || (own && IsGroupProperty(hostId, path[^1].Property))
            || TakesItemValues(hostId)
            || (ReadsByRule(hostId, path, rowSegmentIndex + 1) && !IsBoundInRows(hostId, path));
    }

    private int CountPushableBindingsInsideHost(UIComponentId hostId, IReadOnlyList<CompiledUIBinding> bindings)
    {
        var count = 0;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            if (binding.Mode != Primitives.Binding.UIBindingMode.OneWayToSource && IsComponentInside(binding.Address.Component.Id, hostId))
                count++;
        }

        return count;
    }

    private int CollapseBulkCollectionsNoLock(RecursiveChange[] kept, int first)
    {
        var collapsedLengthMask = 0UL;
        var hasLongCollapsedPrefix = false;

        foreach (KeyValuePair<PathPrefix, BulkCollectionStats> entry in _bulkCollections)
        {
            BulkCollectionStats stats = entry.Value;

            if (!stats.HasReset && !stats.HasRemoval)
                continue;

            RecursivePath collectionPath = stats.CollectionPath ?? entry.Key.Path.Take(entry.Key.Length);

            if (!View.Bindings.TryGetControllerCollections(collectionPath, out IReadOnlyList<CompiledUIBinding> collectionBindings, out var materializedParameters))
                continue;

            var addressed = 0;
            var markedWhole = 0;
            int? rowCount = null;

            for (var i = 0; i < collectionBindings.Count; i++)
            {
                CompiledUIBinding binding = collectionBindings[i];

                if (!TryAddressPush(binding, materializedParameters, out var dynamicParameters))
                    continue;

                addressed++;
                UIComponentId hostId = binding.Address.Component.Id;
                var goesWhole = stats.HasReset;

                if (!goesWhole)
                {
                    var prior = _pendingUpdateCount > 0 && _hostUpdateCounts.TryGetValue(hostId, out var h) && h > 0
                        ? (dynamicParameters.Length == 0 ? h : CountHostUpdatesNoLock(hostId, dynamicParameters))
                        : 0;
                    var hostRowUpdates = collectionBindings.Count == 1
                        ? stats.PreRemovalRowUpdates
                        : (_multiHostRowUpdates is not null && _multiHostRowUpdates.TryGetValue((hostId, entry.Key), out var perHostCount) ? perHostCount : 0);
                    var total = prior + stats.PreRemovalCollectionChanges + hostRowUpdates;
                    rowCount ??= CountRows(collectionPath);
                    goesWhole = total > CrowdedHostUpdates && total > rowCount.Value;
                }

                if (goesWhole)
                {
                    _ = _premarkedWholeLists.Add(new UIComponentAddress(hostId, dynamicParameters));
                    markedWhole++;
                }
            }

            if (addressed > 0
                && markedWhole == addressed
                && stats.NewestCollectionKeptSlot >= first
                && !HasWindowRuleUnderRowsNoLock(collectionPath)
                && !HasRowBindingsOutsideWholeHostsNoLock(collectionPath, collectionBindings))
            {
                _collapsedWholePrefixes[entry.Key] = stats.NewestCollectionKeptSlot;

                if (entry.Key.Length < 64)
                    collapsedLengthMask |= 1UL << entry.Key.Length;
                else
                    hasLongCollapsedPrefix = true;
            }
        }

        if (_collapsedWholePrefixes.Count == 0)
            return first;

        var write = kept.Length;

        for (var read = kept.Length - 1; read >= first; read--)
        {
            RecursiveChange change = kept[read];
            RecursivePath path = change.Path;

            if (change.Kind != RecursiveChangeKind.Set
                && _collapsedWholePrefixes.TryGetValue(new PathPrefix(path, path.Count), out var newestSlot)
                && read != newestSlot)
            {
                continue;
            }

            if (IsUnderCollapsedWholeRowNoLock(path, collapsedLengthMask, hasLongCollapsedPrefix))
                continue;

            kept[--write] = change;
        }

        return write;
    }

    private bool IsUnderCollapsedWholeRowNoLock(RecursivePath path, ulong collapsedLengthMask, bool hasLongCollapsedPrefix)
    {
        var pathCount = path.Count;

        if (pathCount < 2)
            return false;

        for (var len = 1; len < pathCount; len++)
        {
            if (path[len].Kind is not (PathSegmentKind.Key or PathSegmentKind.Index))
                continue;

            var lengthPresent = len < 64 ? (collapsedLengthMask & (1UL << len)) != 0 : hasLongCollapsedPrefix;

            if (lengthPresent && _collapsedWholePrefixes.ContainsKey(new PathPrefix(path, len)))
                return true;
        }

        return false;
    }

    private void DiscardControllerChangesNoLock()
    {
        _changeBuffer.Clear();

        _ = Controller.DrainChanges(_changeBuffer);

        _changeBuffer.Clear();
    }

    private struct BulkCollectionStats
    {
        public RecursivePath? CollectionPath;
        public int PreRemovalCollectionChanges;
        public int PreRemovalRowUpdates;
        public int NewestCollectionKeptSlot;
        public bool HasReset;
        public bool HasRemoval;
    }

    /// <summary>The first <see cref="Length"/> segments of a path, compared without building the shorter path.</summary>
    private readonly record struct PathPrefix(RecursivePath Path, int Length);

    private sealed class PathPrefixComparer : IEqualityComparer<PathPrefix>
    {
        public static readonly PathPrefixComparer Instance = new();

        public bool Equals(PathPrefix x, PathPrefix y)
        {
            if (x.Length != y.Length)
                return false;

            for (var i = 0; i < x.Length; i++)
            {
                if (!x.Path[i].Equals(y.Path[i]))
                    return false;
            }

            return true;
        }

        public int GetHashCode(PathPrefix obj)
        {
            HashCode hash = new();

            for (var i = 0; i < obj.Length; i++)
                hash.Add(obj.Path[i]);

            return hash.ToHashCode();
        }
    }

    private sealed class MultiHostRowKeyComparer : IEqualityComparer<(UIComponentId HostId, PathPrefix Prefix)>
    {
        public static readonly MultiHostRowKeyComparer Instance = new();

        public bool Equals((UIComponentId HostId, PathPrefix Prefix) x, (UIComponentId HostId, PathPrefix Prefix) y)
            => x.HostId.Equals(y.HostId) && PathPrefixComparer.Instance.Equals(x.Prefix, y.Prefix);

        public int GetHashCode((UIComponentId HostId, PathPrefix Prefix) obj)
            => HashCode.Combine(obj.HostId, PathPrefixComparer.Instance.GetHashCode(obj.Prefix));
    }
}
