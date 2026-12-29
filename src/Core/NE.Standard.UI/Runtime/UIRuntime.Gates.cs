using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    // The refusals logged as warnings in the current minute, and when it ends (Environment.TickCount64). Guarded by _stateLock.
    private int _refusalWarnings;
    private long _refusalMinuteEnd;

    private const byte OpenedRenameWrite = UIComponentGateIndex.RenameWriteStep;
    private const byte OpenedRenameCommand = UIComponentGateIndex.RenameCommandStep;
    private const int MaxOpenedRenames = 32;

    // Items on which the server dispatched RenameItemEffect, reopening one inline rename on a host whose Renamable is closed.
    private readonly Lock _openedRenamesLock = new();
    private OrderedDictionary<(UIComponentAddress Host, string Key), byte>? _openedRenames;

    private UIComponentGateIndex Gates => field ??= UIComponentGateIndex.For(View);

    private bool HasOpenedRenames
    {
        get
        {
            lock (_openedRenamesLock)
                return _openedRenames is { Count: > 0 };
        }
    }

    private void NoteOpenedRename(UIComponentAddress host, string key)
    {
        lock (_openedRenamesLock)
        {
            OrderedDictionary<(UIComponentAddress Host, string Key), byte> opened = _openedRenames ??= [];
            (UIComponentAddress Host, string Key) entry = (host, key);

            if (!opened.Remove(entry) && opened.Count >= MaxOpenedRenames)
                opened.RemoveAt(0);

            opened.Add(entry, OpenedRenameWrite | OpenedRenameCommand);
        }
    }

    private void ForgetOpenedRenamesWhere(Func<(UIComponentAddress Host, string Key), bool> predicate)
    {
        lock (_openedRenamesLock)
        {
            if (_openedRenames is not { Count: > 0 } opened)
                return;

            for (var i = opened.Count - 1; i >= 0; i--)
            {
                if (predicate(opened.GetAt(i).Key))
                    opened.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Refuses a command raised on a component the server knows is disabled, loading or hidden — by a static value or the
    /// controller, itself or an ancestor; a host's row event answers to the row it names as well. A row's move, removal or rename
    /// is refused where the host, the row's template or its own item says it may not be dragged, removed or renamed.
    /// </summary>
    /// <remarks>
    /// Refused as an unauthorised command is, so the reader is told the same way; what only the client knows is not read. A drop
    /// (<c>OnDrop</c>) is the command's to judge, as <c>UIDrop</c> says. A row is named by its key, a text: anything else where a
    /// row's key stands is a forged address, which would reach a row by its place past every gate read by key; so is a key no row
    /// holds, on a host whose rows the server holds, and an address with fewer keys than the rows its component stands in. A row
    /// a host draws with another of its templates, by the row's item, is no row of the template the event was raised in.
    /// </remarks>
    private void EnsureEventTargetOpenNoLock(CompiledUIEvent compiledEvent, object?[] dynamicParameters)
    {
        UIComponentId componentId = compiledEvent.Address.ComponentId;

        // Short of a row's key, the gates read by key would read no row, and close nothing.
        if (View.Graph.TryGet(componentId, out UIComponentNode? node) && dynamicParameters.Length < node.ContextParameterCount)
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names fewer row keys than the rows its component stands in.");

        if (IsTriggerEventRefused(compiledEvent, node?.ContextParameterCount ?? 0, dynamicParameters))
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a trigger its field does not offer.");

        UIComponentGateIndex gates = Gates;

        if (gates.IsEmpty)
            return;

        // The row's template root stands under the host, so its chain answers for the host too. Past the host's own keys stands a row's
        // key, unless the event reads a value of its own there (a row's index, a drop).
        RowLookup? hostRowLookup = null;

        if (gates.TryGetRows(componentId, out UIRowGates rows)
            && dynamicParameters.Length >= rows.Abilities.RowParameterCount
            && !ReadsEventValueAt(compiledEvent, rows.Abilities.RowParameterCount - 1))
        {
            if (dynamicParameters[rows.Abilities.RowParameterCount - 1] is not string { Length: > 0 } key)
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row by something other than its key.");

            var rowParameters = TakeDynamicParameters(dynamicParameters, rows.Abilities.RowParameterCount);

            if (rows.Abilities.Items is { } items)
            {
                RowLookup lookedUp = LookUpRowNoLock(items, rowParameters, key);

                if (lookedUp.Missing)
                    throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row its host does not hold.");

                hostRowLookup = lookedUp;
            }

            if (rows.TemplateRootId is UIComponentId rootId)
                componentId = rootId;

            if (hostRowLookup is { } foundHostRow && IsRowFaceVariantsClosedNoLock(gates, rows.FaceVariants, foundHostRow.Item, rowParameters))
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a component that is disabled, loading or hidden.");
        }

        RowLookup? ownRow = EnsureRowsHeldNoLock(gates, compiledEvent, dynamicParameters);

        if (ownRow is { Missing: false } heldOwnRow
            && node?.ParentId is UIComponentId parentHostId
            && gates.TryGetRows(parentHostId, out UIRowGates parentRows)
            && parentRows.TemplateRootId == compiledEvent.Address.ComponentId
            && IsRowFaceVariantsClosedNoLock(gates, parentRows.FaceVariants, heldOwnRow.Item, TakeDynamicParameters(dynamicParameters, parentRows.Abilities.RowParameterCount)))
        {
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a component that is disabled, loading or hidden.");
        }

        if (gates.TryGetEventGate(compiledEvent.Id, out UIComponentGate? eventGate) && IsClosedNoLock(eventGate!, dynamicParameters))
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised for an event whose component switch is off.");

        if (gates.TryGet(componentId, out UIComponentGates? target))
        {
            if (ClosingGateNoLock(target!.Chain, dynamicParameters) is not null)
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a component that is disabled, loading or hidden.");

            if (target.ReadOnly is { } readOnly && ClosesOnReadOnly(compiledEvent, node?.ContextParameterCount ?? 0, dynamicParameters) && IsClosedNoLock(readOnly, dynamicParameters))
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a component that is read-only.");

            if (target.TextRename is { } textRename && compiledEvent.Address.EventName == EventNames.Rename && IsTextRenameRefusedNoLock(textRename, dynamicParameters, OpenedRenameCommand))
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a text component whose Renamable is false.");
        }

        if (!gates.TryGetRowRoot(compiledEvent.Address.ComponentId, out UIRowAbilities? row) || !IsRowsOwnEvent(compiledEvent.Address.EventName))
            return;

        // A row's own event is the row's whatever its ability: one named by anything but its key is a forged address.
        if (!IsNamedByKey(row!, dynamicParameters))
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row by something other than its key.");

        var renameStep = compiledEvent.Address.EventName == EventNames.Rename ? OpenedRenameCommand : (byte)0;

        // The row looked up once: the lookup that found it held answers for its abilities too.
        if (EventAbility(compiledEvent.Address.EventName) is UIComponentGateKind ability
            && (ownRow is { } held
                ? IsRowRefusedNoLock(row!, ability, TakeDynamicParameters(dynamicParameters, row!.RowParameterCount), held, renameStep)
                : IsRowRefusedNoLock(row!, ability, dynamicParameters, renameStep)))
        {
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a row whose {ability} is false.");
        }

        if (compiledEvent.Address.EventName == EventNames.TabPin && row!.Host?.TabPin is { } tabPin && IsClosedNoLock(tabPin, dynamicParameters))
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a strip whose tab menu does not offer pinning.");

        if (compiledEvent.Address.EventName == EventNames.ItemMenuEntry && IsTabMenuEntryRefusedNoLock(compiledEvent.Address.ComponentId, row!, dynamicParameters))
            throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names an entry its tab menu does not offer.");
    }

    /// <summary>
    /// Whether a trigger event (<c>trigger-search</c>, <c>trigger-select</c>, <c>trigger-click</c>) names a prefix its field does not
    /// offer; a call with no event values when the command reads none (a literal overload in a test) is left alone.
    /// </summary>
    private bool IsTriggerEventRefused(CompiledUIEvent compiledEvent, int contextParameterCount, object?[] dynamicParameters)
    {
        if (compiledEvent.Address.EventName is not (EventNames.TriggerSearch or EventNames.TriggerSelect or EventNames.TriggerClick))
            return false;

        if (!View.State.TryGetValue(compiledEvent.Address.ComponentId, ITextEntryInputComponent.TriggersProperty, out CompiledUIPropertyValue? value)
            || value.Value is not IReadOnlyList<UITextTrigger> { Count: > 0 } triggers)
        {
            return true;
        }

        if (dynamicParameters.Length <= contextParameterCount)
            return ReadsEventValueAt(compiledEvent, 0);

        if (dynamicParameters[contextParameterCount] is not string prefix)
            return true;

        for (var i = 0; i < triggers.Count; i++)
        {
            if (string.Equals(triggers[i].Prefix, prefix, StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a read-only input refuses the event: any edit, submit, search, trigger or upload of its own; focus, pointer,
    /// inline text rename, and events declared through <c>IReadOnlyInteractiveComponent</c> stay open.
    /// </summary>
    private static bool ClosesOnReadOnly(CompiledUIEvent compiledEvent, int contextParameterCount, object?[] dynamicParameters)
    {
        if (compiledEvent.Address.EventName is EventNames.Focus or EventNames.Blur or EventNames.HoverStart or EventNames.HoverEnd or EventNames.Rename)
            return false;

        if (!compiledEvent.AllowsWhenReadOnly)
            return true;

        if (compiledEvent.ReadOnlyAllowedValues.Length == 0)
            return false;

        if (dynamicParameters.Length <= contextParameterCount || dynamicParameters[contextParameterCount] is not string firstValue)
            return true;

        for (var i = 0; i < compiledEvent.ReadOnlyAllowedValues.Length; i++)
        {
            if (string.Equals(compiledEvent.ReadOnlyAllowedValues[i], firstValue, StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a standalone text component refuses a rename: closed unless <c>Renamable</c> is true or an interaction or
    /// <see cref="Abstractions.Effects.RenameItemEffect"/> opened inline rename on it.
    /// </summary>
    private bool IsTextRenameRefusedNoLock(UITextRenameGate textRename, object?[] dynamicParameters, byte step)
    {
        if (textRename.Renamable is not { } renamable || !IsClosedNoLock(renamable, dynamicParameters))
            return false;

        if (textRename.HasUnscopedInteraction)
            return false;

        if (textRename.ScopedInteractions is null && !HasOpenedRenames)
            return true;

        var parameters = View.Graph.TryGet(textRename.ComponentId, out UIComponentNode? node)
            ? TakeDynamicParameters(dynamicParameters, node.ContextParameterCount)
            : [];

        if (!TryCreateHostAddress(textRename.ComponentId, parameters, out UIComponentAddress address))
            return true;

        if (textRename.ScopedInteractions is not null && textRename.ScopedInteractions.Contains(address))
            return false;

        return !TryConsumeOpenedRename((address, string.Empty), textRename.Steps, step);
    }

    private static bool TryCreateHostAddress(UIComponentId hostId, object?[] hostParameters, out UIComponentAddress address)
    {
        for (var i = 0; i < hostParameters.Length; i++)
        {
            if (!UIRowKeys.IsKey(hostParameters[i]))
            {
                address = default;
                return false;
            }
        }

        address = new UIComponentAddress(hostId, hostParameters);
        return true;
    }

    private bool TryConsumeOpenedRename((UIComponentAddress Host, string Key) entry, byte availableSteps, byte step)
    {
        if (step == 0)
            return false;

        lock (_openedRenamesLock)
        {
            if (_openedRenames is not { } opened || !opened.TryGetValue(entry, out var mask))
                return false;

            var effective = (byte)(mask & availableSteps);

            if ((effective & step) == 0)
                return false;

            var next = step == OpenedRenameCommand ? (byte)0 : (byte)(effective & ~step);

            if (next == 0)
                _ = opened.Remove(entry);
            else
                opened[entry] = next;

            return true;
        }
    }

    /// <summary>
    /// Refuses an event raised in a row a host no longer holds, or never held: each row the component stands in is looked up by its key
    /// where the server holds its host's rows. Where the host picks a row's template by its item, the row must be one the template the
    /// event stands in draws. Answers the lookup of the component's own row, where it is a row's template root, for its abilities to
    /// read.
    /// </summary>
    private RowLookup? EnsureRowsHeldNoLock(UIComponentGateIndex gates, CompiledUIEvent compiledEvent, object?[] dynamicParameters)
    {
        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(compiledEvent.Address.ComponentId);
        RowLookup? own = null;

        for (var i = 0; i < scopes.Count; i++)
        {
            _ = gates.TryGetRowRoot(scopes[i], out UIRowAbilities? row);
            _ = gates.TryGetRowVariant(scopes[i], out UIRowVariant? variant);

            // A variant reads the very rows its root's abilities do, so one lookup answers both.
            if ((row?.Items ?? variant?.Items) is not { } items)
                continue;

            var count = row?.RowParameterCount ?? variant!.RowParameterCount;

            if (dynamicParameters.Length < count || dynamicParameters[count - 1] is not string { Length: > 0 } key)
                continue;

            RowLookup lookup = LookUpRowNoLock(items, TakeDynamicParameters(dynamicParameters, count), key);

            if (lookup.Missing && row?.Items is not null)
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised in a row its host does not hold.");

            if (variant is not null && IsOtherTemplatesRow(variant, lookup.Item))
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row its template does not draw.");

            if (variant is not null && IsMenuEntryClosed(variant, lookup.Item))
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' was raised on a component that is disabled, loading or hidden.");

            if (variant is not null
                && scopes[i] == compiledEvent.Address.ComponentId
                && IsPassiveMenuRootEvent(variant, lookup.Item))
            {
                throw new UnauthorizedAccessException($"Command '{compiledEvent.Command}' names a row its template does not draw.");
            }

            if (row?.Items is not null && scopes[i] == compiledEvent.Address.ComponentId)
                own = lookup;
        }

        return own;
    }

    /// <summary>
    /// Whether a row's item is drawn by another of its host's templates than <paramref name="variant"/>'s, by its key property as the
    /// renderer picks it, or for a menu's submenu slot whose parent entry is passive or holds no sub-entries. A row the server cannot read
    /// refuses nothing.
    /// </summary>
    private bool IsOtherTemplatesRow(UIRowVariant variant, object? item)
    {
        if (item is null)
            return false;

        if (variant.IsSubmenuSlot)
            return item is IMenuItemModel submenuOwner && (!HasEntries(submenuOwner) || submenuOwner.Kind is UIMenuItemKind.Header or UIMenuItemKind.Separator);

        var resolved = variant.CompositeBaseKey is string baseKey
            ? ItemTemplateSelection.ResolveCompositeVariant(View.Graph, variant.HostId, baseKey, variant.KeyProperty, item)
            : ItemTemplateSelection.ResolveVariant(View.Graph, variant.HostId, variant.KeyProperty, variant.FallbackKey, item);

        return !string.Equals(resolved, variant.VariantKey, StringComparison.Ordinal);
    }

    /// <summary>Whether an enclosing menu entry (or submenu owner) is disabled or hidden at every breakpoint.</summary>
    private static bool IsMenuEntryClosed(UIRowVariant variant, object? item)
        => variant.IsMenu && item is IMenuItemModel entry && IsEntryClosed(entry);

    /// <summary>Whether an event declared directly on a menu entry's own template root is refused because the entry is a header, separator or submenu group.</summary>
    private static bool IsPassiveMenuRootEvent(UIRowVariant variant, object? item)
        => variant.IsMenu
            && !variant.IsSubmenuSlot
            && item is IMenuItemModel entry
            && (entry.Kind is UIMenuItemKind.Header or UIMenuItemKind.Separator || (variant.OpensSubmenus && HasEntries(entry)));

    /// <summary>
    /// Whether a tab menu's entry event names an entry the strip's menu does not offer the application: none of its entries by that key,
    /// one of the strip's own, a rule or a caption, an entry opening others, or one disabled or hidden — itself or the entry it stands
    /// under. The entry's key stands past the tab's.
    /// </summary>
    private bool IsTabMenuEntryRefusedNoLock(UIComponentId tabRootId, UIRowAbilities row, object?[] dynamicParameters)
    {
        // The strip's own entries run on the page, never as the application's event.
        if (dynamicParameters.Length <= row.RowParameterCount || dynamicParameters[row.RowParameterCount] is not string { Length: > 0 } entryKey || entryKey.StartsWith(UITabMenu.Prefix, StringComparison.Ordinal))
            return true;

        // The menu's entries are composed with the strip; a menu bound elsewhere is the author's, whose entries are not read here.
        if (!View.Graph.TryGet(tabRootId, out UIComponentNode? root)
            || root.ParentId is not UIComponentId hostId
            || !View.Graph.TryGetSlot(hostId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.TabMenu)
            || !View.State.TryGetValue(slot.RootComponentId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? items)
            || items is not { IsBind: false, Value: IEnumerable entries })
        {
            return false;
        }

        return !IsOfferedEntry(entries, entryKey);
    }

    /// <summary>Whether a menu's entries, at any depth, offer the key as one that runs: an open, plain entry under open ones.</summary>
    private static bool IsOfferedEntry(IEnumerable entries, string key)
    {
        foreach (var candidate in entries)
        {
            if (candidate is not IMenuItemModel entry || IsEntryClosed(entry))
                continue;

            var opensOthers = HasEntries(entry);

            if (string.Equals(entry.Id, key, StringComparison.Ordinal))
                return !opensOthers && entry.Kind is not (UIMenuItemKind.Header or UIMenuItemKind.Separator);

            if (opensOthers && IsOfferedEntry(entry.Items, key))
                return true;
        }

        return false;
    }

    /// <summary>Whether a menu's entry is closed by its own item: disabled, or hidden at every width.</summary>
    private static bool IsEntryClosed(IMenuItemModel entry)
        => UIComponentGateIndex.Closes(UIComponentGateKind.Enabled, entry.Enabled) || UIComponentGateIndex.Closes(UIComponentGateKind.Visibility, entry.Visibility);

    private static bool HasEntries(IMenuItemModel entry)
    {
        foreach (IMenuItemModel _ in entry.Items)
            return true;

        return false;
    }

    /// <summary>Whether one of the event's arguments reads the value it carries at <paramref name="position"/> of its keys.</summary>
    private static bool ReadsEventValueAt(CompiledUIEvent compiledEvent, int position)
    {
        for (var i = 0; i < compiledEvent.Arguments.Length; i++)
        {
            CompiledUIActionArgument argument = compiledEvent.Arguments[i];

            if (argument.Kind == CompiledUIActionArgumentKind.EventKey && argument.Value switch { int at => at, long at => at, _ => -1L } == position)
                return true;
        }

        return false;
    }

    /// <summary>Whether an event is a row's own — a move, a removal, a rename, a tab's pin, an entry of a tab's menu — rather than a component's in it.</summary>
    private static bool IsRowsOwnEvent(string eventName)
        => eventName is EventNames.ItemMenuEntry or EventNames.TabPin || EventAbility(eventName) is not null;

    /// <summary>Whether the keys name the row by its key, a text, where the row's key stands.</summary>
    private static bool IsNamedByKey(UIRowAbilities row, object?[] dynamicParameters)
        => dynamicParameters.Length >= row.RowParameterCount && dynamicParameters[row.RowParameterCount - 1] is string { Length: > 0 };

    /// <summary>The ability a row's own event needs: a move its <c>CanDrag</c>, a removal its <c>CanRemove</c>, a rename its <c>CanRename</c>.</summary>
    private static UIComponentGateKind? EventAbility(string eventName)
        => eventName switch
        {
            EventNames.Move => UIComponentGateKind.CanDrag,
            EventNames.Remove => UIComponentGateKind.CanRemove,
            EventNames.Rename => UIComponentGateKind.CanRename,
            _ => null
        };

    /// <summary>
    /// Whether the row the keys name may not do what <paramref name="ability"/> asks: its host, its template's ability, or its own item
    /// says false; or the row is not named by its key, a text — an index would reach a row by its place, past its item's word — or
    /// names a row its host's rows, read, do not hold. Rows the server cannot read refuse nothing, as a gate it cannot read closes nothing.
    /// </summary>
    /// <remarks>The item is read only for an event or a write that names its row, never on a render or an ordinary value.</remarks>
    private bool IsRowRefusedNoLock(UIRowAbilities row, UIComponentGateKind ability, object?[] dynamicParameters, byte renameStep = 0)
    {
        var count = row.RowParameterCount;

        if (dynamicParameters.Length < count || dynamicParameters[count - 1] is not string { Length: > 0 } key)
            return true;

        var rowParameters = TakeDynamicParameters(dynamicParameters, count);

        return IsRowRefusedNoLock(row, ability, rowParameters, row.Items is { } items ? LookUpRowNoLock(items, rowParameters, key) : default, renameStep);
    }

    /// <summary>
    /// Whether the row <paramref name="lookup"/> found under <paramref name="rowParameters"/> — the row's own keys, its key last — may
    /// not do what <paramref name="ability"/> asks: not held, its host's switch closed, its template's ability closed, or its own item
    /// saying false.
    /// </summary>
    private bool IsRowRefusedNoLock(UIRowAbilities row, UIComponentGateKind ability, object?[] rowParameters, RowLookup lookup, byte renameStep = 0)
    {
        if (lookup.Missing)
            return true;

        if (row.For(ability) is { } gate && IsClosedNoLock(gate, rowParameters))
            return true;

        if (lookup.Item is IItemAbilitiesModel item && UIComponentGateIndex.Closes(ability, UIRowAbilities.Read(item, ability)))
            return true;

        return row.Host is { } host && IsHostAbilityRefusedNoLock(host, ability, row.RowParameterCount, rowParameters, row.RenameSteps, renameStep);
    }

    /// <summary>
    /// Whether the host itself closes <paramref name="ability"/> for the row: <c>Draggable</c> off for a move, <c>Removable</c> off for a
    /// removal, or <c>Renamable</c> off without the strip's tab menu or a <c>RenameItemEffect</c> opening rename on the item.
    /// </summary>
    private bool IsHostAbilityRefusedNoLock(UIHostRowGates host, UIComponentGateKind ability, int rowParameterCount, object?[] rowParameters, byte renameSteps, byte renameStep)
    {
        if (ability == UIComponentGateKind.CanDrag)
            return host.Draggable is { } draggable && IsClosedNoLock(draggable, rowParameters);

        if (ability == UIComponentGateKind.CanRemove)
            return host.Removable is { } removable && IsClosedNoLock(removable, rowParameters);

        if (ability != UIComponentGateKind.CanRename || host.Renamable is not { } renamable || !IsClosedNoLock(renamable, rowParameters))
            return false;

        if (host.TabMenuEntries is { } tabMenuEntries
            && (!TryReadGateNoLock(tabMenuEntries, rowParameters, out var entriesValue)
                || (entriesValue is UITabMenuEntries entries && entries.HasFlag(UITabMenuEntries.Rename))))
        {
            return false;
        }

        if (rowParameterCount <= 0 || rowParameters[rowParameterCount - 1] is not string { Length: > 0 } key)
            return true;

        if (host.InteractionKeys is not null && host.InteractionKeys.Contains(key))
            return false;

        if (host.ScopedInteractionKeys is null && !HasOpenedRenames)
            return true;

        var hostParameters = TakeDynamicParameters(rowParameters, rowParameterCount - 1);

        if (!TryCreateHostAddress(host.HostId, hostParameters, out UIComponentAddress hostAddress))
            return true;

        if (host.ScopedInteractionKeys is not null && host.ScopedInteractionKeys.Contains((hostAddress, key)))
            return false;

        return !TryConsumeOpenedRename((hostAddress, key), renameSteps, renameStep);
    }

    /// <summary>
    /// What a host's rows hold of one row: <see cref="Item"/>, the row's item where it is held; <see cref="Missing"/> where the rows,
    /// read, hold none of the key. Neither where the collection itself cannot be read, which refuses nothing.
    /// </summary>
    private readonly record struct RowLookup(bool Missing, object? Item);

    /// <summary>
    /// Looks a row up by its key, once for every gate that reads it: a declared row, or the controller's, read under its key first and
    /// the collection read only where that finds nothing, to tell a row not held from rows that cannot be read.
    /// </summary>
    private RowLookup LookUpRowNoLock(UIRowItems items, object?[] rowParameters, string key)
    {
        if (items.Declared is { } declared)
        {
            var row = FindDeclaredRow(declared, key);

            return new RowLookup(row is null, row);
        }

        if (items.Bound is not { } bound || !TryResolveGatePath(bound, rowParameters, out RecursivePath path))
            return default;

        if (TryReadGatePathNoLock(bound, path.AppendKey(key), out var found))
            return new RowLookup(Missing: false, found);

        return new RowLookup(TryReadGatePathNoLock(bound, path, out _), Item: null);
    }

    /// <summary>The controller path a bound gate reads for the row keys given; false for a binding with more keys than the call names.</summary>
    private bool TryResolveGatePath(UIComponentGate gate, object?[] dynamicParameters, out RecursivePath path)
    {
        if (gate.FixedPath is RecursivePath fixedPath)
        {
            path = fixedPath;
            return true;
        }

        if (gate.Binding is not CompiledUIBinding binding || dynamicParameters.Length < gate.DynamicCount)
        {
            path = RecursivePath.Empty;
            return false;
        }

        for (var i = 0; i < gate.DynamicCount; i++)
        {
            if (dynamicParameters[i] is not string { Length: > 0 })
            {
                path = RecursivePath.Empty;
                return false;
            }
        }

        // An ancestor reads the outer keys alone, outermost first.
        path = View.Bindings.Resolve(binding, TakeDynamicParameters(dynamicParameters, gate.DynamicCount)).Path;
        return true;
    }

    /// <summary>
    /// Whether a client write lands on a component the server knows the reader may not write: closed by itself or an ancestor,
    /// read-only, a value outside its bounds, a day not on offer, a text past its length or one the component's own check refuses;
    /// in a row template another variant draws; for a choice of rows, a selection property closed by <c>SelectionMode</c>, a cleared
    /// single choice offering no clear, or a newly chosen row that may not be chosen or is disabled; a viewer's query naming a term its
    /// host does not offer; or a row's rename or tree move its abilities refuse.
    /// </summary>
    private bool IsWriteRefusedNoLock(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ref ClientValueRead? read, ClientChangeSet? changeSet = null, int currentIndex = -1, HashSet<int>? refusedIndices = null)
    {
        UIComponentGateIndex gates = Gates;
        UIProperty property = update.Address.Property;

        // A tab's order and pin are the server's to write, from a drag's or a pin's place; the page's own write of either is never taken.
        if (property == TabItemComponent.OrderProperty || property == TabItemComponent.PinnedProperty)
            return true;

        UIComponentId componentId = update.Address.Component.Id;
        var dynamicParameters = update.Address.Component.DynamicParameters;

        if (View.Graph.TryGet(componentId, out UIComponentNode? componentNode))
        {
            for (var i = 0; i < componentNode.ContextParameterCount; i++)
            {
                if (i >= dynamicParameters.Length || dynamicParameters[i] is not string { Length: > 0 })
                    return true;
            }
        }

        if (property == IItemsComponent.QueryProperty && IsQueryWriteRefused(update, resolution, ref read))
            return true;

        if (property == ISelectedKeyComponent.SelectedKeyProperty
            && componentNode is not null
            && componentNode.TypeKey == TabsComponent.ComponentTypeKey
            && IsTabChoiceRefusedNoLock(gates, componentId, dynamicParameters, update.Value, resolution))
        {
            return true;
        }

        if ((property == ItemsViewComponent.FirstVisibleKeyProperty || property == ItemsViewComponent.LastVisibleKeyProperty)
            && IsVisibleKeyWriteRefusedNoLock(gates, componentId, property, dynamicParameters, update.Value))
        {
            return true;
        }

        if (gates.IsEmpty)
            return false;

        if (IsRowVariantWriteRefusedNoLock(gates, componentId, dynamicParameters))
            return true;

        // Any component's IsOpen, a package's popup included, not the flyout's alone: a popup's close arrives from an outside click or
        // Escape, which nothing on the client refuses, so it is never answered with a reopening once its row and template are valid.
        if (property == IOpenableComponent.IsOpenProperty && update.Value is false)
            return false;

        if (IsMenuScopeWriteClosedNoLock(gates, componentId, dynamicParameters))
            return true;

        if (gates.TryGet(componentId, out UIComponentGates? target))
        {
            if (ClosingGateNoLock(target!.Chain, dynamicParameters) is { } closing)
            {
                // Said in the log, unlike a disabled or loading one's: a page writes to a hidden field only by the author's design (a
                // picker opened from elsewhere) or by a forged call, and the field going back to its value says nothing to either.
                if (closing.Kind == UIComponentGateKind.Visibility && View.Graph.TryGet(componentId, out UIComponentNode? node))
                    TryLog((property, node, level: RefusalLevelNoLock()), static (logger, state) => Log.HiddenWriteRefused(logger, state.level, state.property.Name, state.node.TypeKey, state.node.AuthoringId));

                return true;
            }

            if ((target.ReadOnly is { } readOnly && property != IRenamableComponent.RenamedTitleProperty && IsClosedNoLock(readOnly, dynamicParameters))
                || (target.Values is { } checks && IsValueRefusedNoLock(checks, target.WriteCheck, update, resolution, ref read, changeSet, currentIndex, refusedIndices))
                || (target.WriteCheck is { } writeCheck && !UIComponentGateIndex.IsInteractionTarget(View, componentId, property) && IsCheckRefusedNoLock(writeCheck, update, resolution, ref read))
                || (target.TextRename is { } textRename && property == IRenamableComponent.RenamedTitleProperty && !UIComponentGateIndex.IsInteractionTarget(View, componentId, property) && IsTextRenameRefusedNoLock(textRename, dynamicParameters, OpenedRenameWrite)))
            {
                return true;
            }
        }

        if (gates.TryGetRows(componentId, out UIRowGates rows) && IsChoice(property, rows))
            return IsChoiceRefusedNoLock(gates, rows, update, resolution, ref read);

        if (WriteAbility(property) is not UIComponentGateKind ability || !gates.TryGetRowRoot(componentId, out UIRowAbilities? row))
            return false;

        if (!UIComponentGateIndex.IsInteractionTarget(View, componentId, property))
        {
            var renameStep = property == IRenamableComponent.RenamedTitleProperty ? OpenedRenameWrite : (byte)0;

            if (IsRowRefusedNoLock(row!, ability, dynamicParameters, renameStep))
                return true;
        }

        return property == TreeNodeComponent.DropTargetProperty && IsTreeDropRefusedNoLock(gates, componentId, row!, dynamicParameters, update.Value);
    }

    /// <summary>
    /// Whether the page's write of a host's query names a term the host does not offer, read as the write reads it; a value that is no
    /// query is left to the write, which refuses it.
    /// </summary>
    private bool IsQueryWriteRefused(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, ref ClientValueRead? read)
    {
        read ??= ReadClientValue(resolution.Binding, update.Value);

        if (read.Value.Normalization == UIFormattedValueNormalization.Rejected)
            return false;

        if (read.Value.Value is null)
            return IsViewerQueryRefusedNoLock(update.Address.Component.Id, update.Address.Component.DynamicParameters, resolution, UIItemsQuery.Empty);

        if (!RecursiveValueCoercion.TryCoerce(read.Value.Value, typeof(UIItemsQuery), out var coerced) || coerced is not UIItemsQuery query)
            return false;

        read = new ClientValueRead(read.Value.Normalization, query);

        return IsViewerQueryRefusedNoLock(update.Address.Component.Id, update.Address.Component.DynamicParameters, resolution, query);
    }

    private bool IsVisibleKeyWriteRefusedNoLock(UIComponentGateIndex gates, UIComponentId componentId, UIProperty property, object?[] dynamicParameters, object? value)
    {
        if (UIComponentGateIndex.IsInteractionTarget(View, componentId, property) || value is null)
            return false;

        if (value is not string { Length: > 0 } key)
            return true;

        return gates.TryGetRows(componentId, out UIRowGates rows)
            && rows.Abilities.Items is { } items
            && dynamicParameters.Length == rows.Abilities.RowParameterCount - 1
            && LookUpRowNoLock(items, AppendDynamicParameter(dynamicParameters, key), key).Missing;
    }

    /// <summary>
    /// Whether a fixed tab strip's chosen key clears a non-empty choice without an interaction, names a tab the strip does not declare,
    /// or names one whose caption is disabled, loading or hidden; a tab already chosen on the controller stays allowed.
    /// </summary>
    private bool IsTabChoiceRefusedNoLock(UIComponentGateIndex gates, UIComponentId componentId, object?[] dynamicParameters, object? value, CompiledUIBindingResolution resolution)
    {
        if (value is null or "")
            return IsChoiceClearRefused(componentId, ISelectedKeyComponent.SelectedKeyProperty, resolution);

        if (value is not string key)
            return true;

        var current = resolution.Source.Kind == CompiledUIBindingSourceKind.Controller ? TryGetControllerValue(resolution.Path) : null;

        if (IsChosen(current, key))
            return false;

        if (!View.Graph.TryGetSlot(componentId, UIComponentSlotKind.Region, out UIComponentSlot? captionSlot, TabRegionNames.Caption(key)))
            return true;

        return gates.TryGet(captionSlot.RootComponentId, out UIComponentGates? captionGates) && IsClosedNoLock(captionGates!.Chain, dynamicParameters);
    }

    /// <summary>
    /// Whether clearing a single-choice control (<c>null</c> or <c>""</c>) is refused: allowed only where an interaction writes the
    /// property or the controller already holds an empty choice.
    /// </summary>
    private bool IsChoiceClearRefused(UIComponentId componentId, UIProperty property, CompiledUIBindingResolution resolution)
    {
        if (UIComponentGateIndex.IsInteractionTarget(View, componentId, property))
            return false;

        if (resolution.Source.Kind != CompiledUIBindingSourceKind.Controller)
            return true;

        return Controller.TryGetRecursiveValue(resolution.Path, out var held) && ToChoiceKey(held) is { Length: > 0 };
    }

    /// <summary>
    /// The level a refusal the log is told of goes at: a warning while this runtime has written fewer than
    /// <see cref="UISecurityOptions.RefusalWarningsPerMinute"/> this minute, a debug line past it — a forged page in a loop would
    /// otherwise flood the log.
    /// </summary>
    private LogLevel RefusalLevelNoLock()
    {
        var now = Environment.TickCount64;

        if (now >= _refusalMinuteEnd)
        {
            _refusalMinuteEnd = now + 60_000;
            _refusalWarnings = 0;
        }

        if (_refusalWarnings >= _application.Security.RefusalWarningsPerMinute)
            return LogLevel.Debug;

        _refusalWarnings++;

        return LogLevel.Warning;
    }

    /// <summary>
    /// Answers a refused write with the value the server holds, so the field the reader changed goes back to it.
    /// </summary>
    private ServerValueUIUpdate AnswerRefusedWriteNoLock(ClientValueUIUpdate update, CompiledUIBindingResolution resolution)
    {
        if (resolution.Source.Kind == CompiledUIBindingSourceKind.Controller)
            return BuildServerValueNoLock(resolution.Binding, resolution.Path, BindingKeys(update, resolution.Binding));

        // A static list's row is no value the server holds: the property's fallback answers.
        bool? content = false;

        return BuildServerValueNoLock(resolution.Binding, resolution.Path, BindingKeys(update, resolution.Binding), value: null, ref content);
    }

    private bool IsClosedNoLock(UIComponentGate[] gates, object?[] dynamicParameters)
        => ClosingGateNoLock(gates, dynamicParameters) is not null;

    /// <summary>The first of the gates that closes the component for the row keys given, or null where none does.</summary>
    private UIComponentGate? ClosingGateNoLock(UIComponentGate[] gates, object?[] dynamicParameters)
    {
        for (var i = 0; i < gates.Length; i++)
        {
            if (IsClosedNoLock(gates[i], dynamicParameters))
                return gates[i];
        }

        return null;
    }

    /// <summary>
    /// Whether one gate closes the component for the row keys given: a static closing value, or the controller's value now. A value
    /// the server cannot read — a row that is not there, a binding with more keys than the call names — closes nothing.
    /// </summary>
    private bool IsClosedNoLock(UIComponentGate gate, object?[] dynamicParameters)
        => gate.Binding is null || (TryReadGateNoLock(gate, dynamicParameters, out var value) && UIComponentGateIndex.Closes(gate.Kind, value));

    /// <summary>
    /// The value a bound gate reads for the row keys given — the controller's, or a declared row's — in the property's own shape; false
    /// for a row that is not there or a binding with more keys than the call names.
    /// </summary>
    private bool TryReadGateNoLock(UIComponentGate gate, object?[] dynamicParameters, out object? value)
    {
        value = null;

        if (gate.Binding is not CompiledUIBinding binding || !TryResolveGatePath(gate, dynamicParameters, out RecursivePath path))
            return false;

        if (!TryReadGatePathNoLock(gate, path, out var read))
        {
            if (!binding.Optional)
                return false;

            if (path.Count > 1 && (!TryReadGatePathNoLock(gate, path.Take(path.Count - 1), out var parent) || parent is null))
                return false;

            read = null;
        }

        if (read is null
            && binding.TargetFallbackValue is not null
            && !UIComponentGateIndex.IsInteractionTarget(View, binding.Address.Component.Id, binding.Address.Property))
        {
            read = binding.TargetFallbackValue;
        }

        value = UIBoundValueConverter.Convert(read, binding.TargetValueType);
        return true;
    }

    /// <summary>What a gate's path holds: off the rows declared on its host where it reads one of them, else off the controller.</summary>
    private bool TryReadGatePathNoLock(UIComponentGate gate, RecursivePath path, out object? value)
        => gate.Declared is { } declared ? TryReadDeclaredValue(declared, path, out value) : Controller.TryGetRecursiveValue(path, out value);
}
