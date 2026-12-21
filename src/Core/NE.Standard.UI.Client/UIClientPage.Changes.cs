using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

/// <summary>A row a host holds: its key and the item the change set carried.</summary>
public sealed record UIClientRowEntry(string Key, object? Item);

internal sealed class UIClientRowBuffer
{
    private Dictionary<string, int>? _indexByKey;

    public List<UIClientRowEntry> Items { get; } = [];

    public void Clear()
    {
        Items.Clear();
        _indexByKey?.Clear();
    }

    public void ResetFrom(List<UIClientRowEntry> rows)
    {
        Items.Clear();
        Items.AddRange(rows);
        _indexByKey = null;
    }

    public void InsertAt(int index, UIClientRowEntry entry)
    {
        var clamped = Math.Clamp(index, 0, Items.Count);

        if (clamped == Items.Count)
        {
            Items.Add(entry);
            _indexByKey?[entry.Key] = Items.Count - 1;
            return;
        }

        Items.Insert(clamped, entry);
        _indexByKey = null;
    }

    public void RemoveAt(int index)
    {
        Items.RemoveAt(index);
        _indexByKey = null;
    }

    public void ReplaceAt(int index, UIClientRowEntry entry)
    {
        var previousKey = Items[index].Key;
        Items[index] = entry;

        if (_indexByKey is not null)
        {
            if (!string.Equals(previousKey, entry.Key, StringComparison.Ordinal))
                _ = _indexByKey.Remove(previousKey);

            _indexByKey[entry.Key] = index;
        }
    }

    public void Move(int oldIndex, int newIndex)
    {
        UIClientRowEntry entry = Items[oldIndex];
        Items.RemoveAt(oldIndex);
        Items.Insert(Math.Clamp(newIndex, 0, Items.Count), entry);
        _indexByKey = null;
    }

    public int IndexOf(string? key, int? index)
    {
        if (key is not null)
            return TryGetIndexByKey(key, out var found) ? found : -1;

        return index is int at && at >= 0 && at < Items.Count ? at : -1;
    }

    public bool TryGetByKey(string key, [NotNullWhen(true)] out UIClientRowEntry? entry)
    {
        if (TryGetIndexByKey(key, out var at))
        {
            entry = Items[at];
            return true;
        }

        entry = null;
        return false;
    }

    private bool TryGetIndexByKey(string key, out int index)
    {
        if (Items.Count <= 8)
        {
            for (var i = 0; i < Items.Count; i++)
            {
                if (string.Equals(Items[i].Key, key, StringComparison.Ordinal))
                {
                    index = i;
                    return true;
                }
            }

            index = -1;
            return false;
        }

        if (_indexByKey is null)
        {
            _indexByKey = new Dictionary<string, int>(Items.Count, StringComparer.Ordinal);
            for (var i = 0; i < Items.Count; i++)
                _indexByKey[Items[i].Key] = i;
        }

        return _indexByKey.TryGetValue(key, out index);
    }
}

public sealed partial class UIClientPage
{
    private static readonly JsonSerializerOptions ItemJsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private void ApplyNoLock(ServerChangeSet changes)
    {
        ServerUIUpdate[] updates = changes.Updates;

        for (var i = 0; i < updates.Length; i++)
        {
            switch (updates[i])
            {
                case ServerValueUIUpdate value:
                    ApplyValueNoLock(value);
                    break;
                case ServerCollectionChangeUIUpdate { Action: CollectionUpdateAction.Reset } reset when ReadRefill(updates, i) is { Count: > 0 } refill:
                    RefillNoLock(reset.Component, refill);
                    i += refill.Count;
                    break;
                case ServerCollectionChangeUIUpdate collection:
                    ApplyCollectionNoLock(collection);
                    break;
                case ServerValidationUIUpdate refusal:
                    FieldNoLock(refusal.Address.Component).Refusal = refusal.Message is null ? null : new UIClientRefusal(refusal.Message, refusal.Severity, refusal.Address.Property, refusal.Content);
                    FieldNoLock(refusal.Address.Component).Touched |= refusal.Message is not null;
                    _ = _changedValidations.Add(refusal.Address.Component);
                    break;
                case ServerPageUIUpdate page:
                    HoldsUnsavedWork = page.HoldsUnsavedWork;
                    if (page.QueryParameters is { Count: > 0 } queryPatch)
                        MergeAddressParametersNoLock(queryPatch);
                    break;
                case ServerFullResyncUIUpdate:
                    _resync = true;
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    /// A value the server gave, as the page takes it: a held field keeps the reader's edit and the value waits aside for a discard;
    /// any other is written, and what was said of the value it replaced goes — a refusal of that property, a bound's of the value.
    /// </summary>
    private void ApplyValueNoLock(ServerValueUIUpdate update)
    {
        UIPropertyAddress address = update.Address;
        var value = View.Bindings.TryGetProperty(new UIPropertyAddress(address.Component.Id, address.Property), out CompiledUIBinding? binding)
            ? CompiledViewWireSerializer.CoerceWireValue(binding.TargetValueType, update.Value)
            : update.Value;

        if (_held.ContainsKey(address))
        {
            _serverValues[address] = value;
            if (update.Content)
                _ = _contentValues.Add(address);
            else
                _ = _contentValues.Remove(address);
            return;
        }

        if (update.Content)
            _ = _contentValues.Add(address);
        else
            _ = _contentValues.Remove(address);

        WriteValueNoLock(address, value, local: false, depth: 0, writes: []);
        ClearShadowedRowValuesNoLock(address);

        if (!_fields.TryGetValue(address.Component, out UIClientField? field))
            return;

        if (field.Refusal?.Property == address.Property)
        {
            field.Refusal = null;
            _ = _changedValidations.Add(address.Component);
        }

        // Bounds that moved judge the reader's value again.
        if (address.Property == IInputComponent.ValueProperty || address.Property == IPeriodInputComponent.EndValueProperty)
        {
            _ = field.WithheldByBounds.Remove(address.Property);
            _ = _serverValues.Remove(address);
            RejudgeBoundsNoLock(address.Component, field);
        }
        else if (address.Property == IBoundedInputComponent.MinProperty || address.Property == IBoundedInputComponent.MaxProperty || address.Property == IPeriodInputComponent.MinDistanceProperty)
        {
            if (field.BoundRefusal is not null || field.WithheldByBounds.Count > 0 || HasHeldComponentValueNoLock(address.Component))
                RejudgeBoundsNoLock(address.Component, field);
        }
    }

    private bool HasHeldComponentValueNoLock(UIComponentAddress component)
        => _held.ContainsKey(new UIPropertyAddress(component, IInputComponent.ValueProperty))
            || _held.ContainsKey(new UIPropertyAddress(component, IPeriodInputComponent.EndValueProperty));

    private void RejudgeBoundsNoLock(UIComponentAddress component, UIClientField field)
    {
        field.BoundRefusal = BoundRefusalNoLock(component);
        _ = _changedValidations.Add(component);

        if (field.BoundRefusal is null && field.WithheldByBounds.Count > 0)
        {
            List<UIClientWrite> deferred = [with(field.WithheldByBounds.Count)];

            foreach (UIProperty withheld in field.WithheldByBounds)
            {
                UIPropertyAddress withheldAddress = new(component, withheld);
                _ = _serverValues.Remove(withheldAddress);
                deferred.Add(new UIClientWrite(withheldAddress, ReadNoLock(component.Id, component.DynamicParameters, withheld)));
            }

            field.WithheldByBounds.Clear();
            _reactions.Add(new UIClientReaction(DeferredWrites: deferred));
        }
    }

    private void ClearShadowedRowValuesNoLock(UIPropertyAddress outer)
    {
        if (!_scopedValues.TryGetValue((outer.Component.Id, outer.Property), out HashSet<UIPropertyAddress>? candidates))
            return;

        List<UIPropertyAddress>? shadowed = null;

        foreach (UIPropertyAddress held in candidates)
        {
            if (held.Component.DynamicParameters.Length >= outer.Component.DynamicParameters.Length
                && !held.Equals(outer)
                && HasRowKeyPrefix(held.Component.DynamicParameters, outer.Component.DynamicParameters))
            {
                if (_held.ContainsKey(held))
                    _serverValues[held] = _values.TryGetValue(outer, out var latest) ? latest : null;
                else
                    (shadowed ??= []).Add(held);
            }
        }

        if (shadowed is null)
            return;

        for (var i = 0; i < shadowed.Count; i++)
        {
            _ = RemoveValueEntryNoLock(shadowed[i]);
            _ = _changedProperties.Add(shadowed[i]);
        }
    }

    internal bool RemoveValueEntryNoLock(UIPropertyAddress address)
    {
        _ = _contentValues.Remove(address);
        if (!_values.Remove(address))
            return false;

        _visibleRowsStamp++;

        if (address.Component.DynamicParameters.Length == 0)
            return true;

        (UIComponentId Id, UIProperty Property) propKey = (address.Component.Id, address.Property);

        if (_scopedValues.TryGetValue(propKey, out HashSet<UIPropertyAddress>? byProp))
        {
            _ = byProp.Remove(address);
            if (byProp.Count == 0)
                _ = _scopedValues.Remove(propKey);
        }

        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(address.Component.Id);
        var count = Math.Min(scopes.Count, address.Component.DynamicParameters.Length);

        for (var i = 0; i < count; i++)
        {
            if (address.Component.DynamicParameters[i] is null)
                continue;

            UIComponentId hostId = HostOf(scopes[i]);
            UIComponentAddress host = new(hostId, ResolveHostRowKeys(hostId, address.Component.DynamicParameters, i));
            var rowKey = KeyString(address.Component.DynamicParameters[i]);

            if (_valuesByRow.TryGetValue((host, rowKey), out HashSet<UIPropertyAddress>? byRow))
            {
                _ = byRow.Remove(address);
                if (byRow.Count == 0)
                {
                    _ = _valuesByRow.Remove((host, rowKey));
                    if (_rowKeysByHost.TryGetValue(host, out HashSet<string>? keys) && keys.Remove(rowKey) && keys.Count == 0)
                        _ = _rowKeysByHost.Remove(host);
                }
            }
        }

        return true;
    }

    internal void SetValueEntryNoLock(UIPropertyAddress address, object? value)
    {
        var isNew = !_values.ContainsKey(address);
        _values[address] = value;
        _visibleRowsStamp++;

        if (!isNew || address.Component.DynamicParameters.Length == 0)
            return;

        (UIComponentId Id, UIProperty Property) propKey = (address.Component.Id, address.Property);

        if (!_scopedValues.TryGetValue(propKey, out HashSet<UIPropertyAddress>? byProp))
        {
            byProp = [];
            _scopedValues.Add(propKey, byProp);
        }

        _ = byProp.Add(address);

        IReadOnlyList<UIComponentId> scopes = View.Graph.GetItemScopes(address.Component.Id);
        var count = Math.Min(scopes.Count, address.Component.DynamicParameters.Length);

        for (var i = 0; i < count; i++)
        {
            if (address.Component.DynamicParameters[i] is null)
                continue;

            UIComponentId hostId = HostOf(scopes[i]);
            UIComponentAddress host = new(hostId, ResolveHostRowKeys(hostId, address.Component.DynamicParameters, i));
            var rowKey = KeyString(address.Component.DynamicParameters[i]);

            if (!_valuesByRow.TryGetValue((host, rowKey), out HashSet<UIPropertyAddress>? byRow))
            {
                byRow = [];
                _valuesByRow.Add((host, rowKey), byRow);
            }

            _ = byRow.Add(address);

            if (!_rowKeysByHost.TryGetValue(host, out HashSet<string>? keys))
            {
                keys = [with(StringComparer.Ordinal)];
                _rowKeysByHost.Add(host, keys);
            }

            _ = keys.Add(rowKey);
        }
    }

    private object?[] ResolveHostRowKeys(UIComponentId hostId, object?[] rowKeys, int depth)
    {
        var prefix = rowKeys[..depth];

        return prefix.Length > 0
            && View.Bindings.TryGetCollection(hostId, out CompiledUIBinding? binding)
            && TryBuildPushedRowKeys(binding.Parameters, prefix, out var pushedKeys)
            ? pushedKeys
            : prefix;
    }

    private static string KeyString(object? key)
        => key as string ?? Convert.ToString(key, CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>
    /// The inserts right after a reset on the same host — a controller's <c>Clear()</c> and its <c>Add</c>s — read as one "the list is now
    /// exactly this", as the page reads them (<c>readCollectionRefill</c>); none where no insert follows.
    /// </summary>
    private static List<ServerCollectionChangeUIUpdate> ReadRefill(ServerUIUpdate[] updates, int reset)
    {
        UIComponentAddress host = ((ServerCollectionChangeUIUpdate)updates[reset]).Component;
        List<ServerCollectionChangeUIUpdate> inserts = [];

        for (var i = reset + 1; i < updates.Length && updates[i] is ServerCollectionChangeUIUpdate { Action: CollectionUpdateAction.Insert } insert && insert.Component == host; i++)
            inserts.Add(insert);

        return inserts;
    }

    /// <summary>
    /// Reconciles a host's rows with a refill by key: a row resent with the same item keeps what the page holds under it — values,
    /// lists, fields — and one redrawn or gone forgets it.
    /// </summary>
    private void RefillNoLock(UIComponentAddress host, List<ServerCollectionChangeUIUpdate> inserts)
    {
        UIClientRowBuffer buffer = RowsForChangeNoLock(host);
        Dictionary<string, UIClientRowEntry> previous = new(buffer.Items.Count, StringComparer.Ordinal);

        foreach (UIClientRowEntry row in buffer.Items)
            previous[row.Key] = row;

        List<UIClientRowEntry> refilled = [];

        // The first insert's rows as they came; each later one's at its index in the list the ones before it left, else last.
        for (var i = 0; i < inserts.Count; i++)
        {
            foreach (ServerCollectionItemChange change in inserts[i].Items)
            {
                UIClientRowEntry row = new(change.Key ?? KeyOf(change.Item), change.Item);

                refilled.Insert(i > 0 && change.Index is int at && at >= 0 && at < refilled.Count ? at : refilled.Count, row);
            }
        }

        for (var i = 0; i < refilled.Count; i++)
        {
            if (!previous.Remove(refilled[i].Key, out UIClientRowEntry? kept))
                continue;

            if (IsSameItem(kept.Item, refilled[i].Item))
                refilled[i] = kept;
            else
                DropRowNoLock(host, kept.Key);
        }

        foreach (var gone in previous.Keys)
            DropRowNoLock(host, gone);

        buffer.ResetFrom(refilled);
        _visibleRowsStamp++;
        _ = _changedCollections.Add(host);
    }

    /// <summary>Whether a row's item is the one it was: the same object, or one that writes the same JSON, as the page compares the items it was sent.</summary>
    private static bool IsSameItem(object? kept, object? item)
        => ReferenceEquals(kept, item) || Equals(kept, item) || JsonSerializer.Serialize(kept, ItemJsonOptions) == JsonSerializer.Serialize(item, ItemJsonOptions);

    private void ApplyCollectionNoLock(ServerCollectionChangeUIUpdate update)
    {
        UIClientRowBuffer rows = RowsForChangeNoLock(update.Component);

        switch (update.Action)
        {
            case CollectionUpdateAction.Reset:
                rows.Clear();
                DropRowNoLock(update.Component, key: null);
                break;
            case CollectionUpdateAction.Insert:
                foreach (ServerCollectionItemChange change in update.Items)
                {
                    UIClientRowEntry row = new(change.Key ?? KeyOf(change.Item), change.Item);

                    rows.InsertAt(change.Index ?? rows.Items.Count, row);
                }

                break;
            case CollectionUpdateAction.Remove:
                var allUnkeyed = update.Items.Length > 1;
                for (var i = 0; allUnkeyed && i < update.Items.Length; i++)
                {
                    if (update.Items[i].Key is not null)
                        allUnkeyed = false;
                }

                if (allUnkeyed)
                {
                    var indices = new int[update.Items.Length];
                    for (var i = 0; i < update.Items.Length; i++)
                        indices[i] = update.Items[i].Index ?? -1;

                    Array.Sort(indices);
                    for (var i = indices.Length - 1; i >= 0; i--)
                    {
                        var at = rows.IndexOf(key: null, indices[i]);
                        if (at < 0 || (i < indices.Length - 1 && indices[i] == indices[i + 1]))
                            continue;

                        DropRowNoLock(update.Component, rows.Items[at].Key);
                        rows.RemoveAt(at);
                    }
                }
                else
                {
                    foreach (ServerCollectionItemChange change in update.Items)
                    {
                        var at = rows.IndexOf(change.Key, change.Index);

                        if (at < 0)
                            continue;

                        DropRowNoLock(update.Component, rows.Items[at].Key);
                        rows.RemoveAt(at);
                    }
                }

                break;
            case CollectionUpdateAction.Replace:
                foreach (ServerCollectionItemChange change in update.Items)
                {
                    var at = rows.IndexOf(change.OldKey ?? change.Key, change.Index);
                    UIClientRowEntry row = new(change.Key ?? KeyOf(change.Item), change.Item);

                    // A row it replaces no longer there is drawn where the change places it, as an insert is.
                    if (at < 0)
                    {
                        rows.InsertAt(change.Index ?? rows.Items.Count, row);
                        continue;
                    }

                    DropRowNoLock(update.Component, rows.Items[at].Key);
                    rows.ReplaceAt(at, row);
                }

                break;
            case CollectionUpdateAction.Move:
                foreach (ServerCollectionMoveChange move in update.Moves)
                {
                    var at = rows.IndexOf(move.Key, move.OldIndex);

                    if (at < 0)
                        continue;

                    rows.Move(at, move.NewIndex ?? rows.Items.Count);
                }

                break;
            default:
                break;
        }

        _visibleRowsStamp++;
        _ = _changedCollections.Add(update.Component);
    }

    /// <summary>The rows a change applies to: the ones the page holds, else — a list nested in a row — those its row's item carried.</summary>
    private UIClientRowBuffer RowsForChangeNoLock(UIComponentAddress host)
    {
        if (!_rows.TryGetValue(host, out UIClientRowBuffer? rows))
        {
            rows = new UIClientRowBuffer();
            rows.ResetFrom(ReadSourceRowsNoLock(host));
            _rows.Add(host, rows);
        }

        return rows;
    }

    /// <summary>The source rows a host holds before client-side filtering or sorting: those the page holds, else the list its binding reads off its row's item or its own static items.</summary>
    private List<UIClientRowEntry> ReadSourceRowsNoLock(UIComponentAddress host)
    {
        if (TryGetHeldRowsNoLock(host, out UIClientRowBuffer? held))
            return held.Items;

        if (ReadNoLock(host.Id, host.DynamicParameters, IItemsComponent.ItemsProperty) is not IEnumerable items || items is string)
            return [];

        List<UIClientRowEntry> rows = [];

        foreach (var item in items)
        {
            if (TryKeyOf(item, out var key))
                rows.Add(new UIClientRowEntry(key, item));
        }

        return rows;
    }

    private bool TryGetHeldRowsNoLock(UIComponentAddress host, [NotNullWhen(true)] out UIClientRowBuffer? held)
    {
        if (_rows.TryGetValue(host, out held))
            return true;

        if (host.DynamicParameters.Length > 0
            && View.Bindings.TryGetCollection(host.Id, out CompiledUIBinding? binding)
            && TryBuildPushedRowKeys(binding.Parameters, host.DynamicParameters, out var pushedKeys))
        {
            return _rows.TryGetValue(new UIComponentAddress(host.Id, pushedKeys), out held);
        }

        held = null;
        return false;
    }

    internal bool TryGetSourceRowNoLock(UIComponentAddress host, string key, [NotNullWhen(true)] out UIClientRowEntry? entry)
    {
        if (TryGetHeldRowsNoLock(host, out UIClientRowBuffer? held))
            return held.TryGetByKey(key, out entry);

        foreach (UIClientRowEntry candidate in ReadSourceRowsNoLock(host))
        {
            if (string.Equals(candidate.Key, key, StringComparison.Ordinal))
            {
                entry = candidate;
                return true;
            }
        }

        entry = null;
        return false;
    }

    private static string KeyOf(object? item)
        => TryKeyOf(item, out var id) ? id : throw new InvalidOperationException($"A row of type '{item?.GetType().Name ?? "null"}' carries no key.");

    private static bool TryKeyOf(object? item, [NotNullWhen(true)] out string? key)
    {
        if (item is IBindableItem { Id: { Length: > 0 } id })
        {
            key = id;
            return true;
        }

        if (ItemContext.TryReadProperty(item, nameof(IBindableItem.Id), out var raw) && raw is string { Length: > 0 } wireId)
        {
            key = wireId;
            return true;
        }

        key = null;
        return false;
    }

    /// <summary>Forgets what the page held under a row that went, or under every row of a host that was reset: values, lists and fields.</summary>
    private void DropRowNoLock(UIComponentAddress host, string? key)
    {
        DropRowValuesNoLock(host, key);

        if (_held.Count > 0)
        {
            List<UIPropertyAddress>? droppedHeld = null;

            foreach (UIPropertyAddress address in _held.Keys)
            {
                if (IsUnderRow(address.Component, host, key))
                    (droppedHeld ??= []).Add(address);
            }

            if (droppedHeld is not null)
            {
                for (var i = 0; i < droppedHeld.Count; i++)
                    _ = _held.Remove(droppedHeld[i]);
            }
        }

        if (_serverValues.Count > 0)
        {
            List<UIPropertyAddress>? droppedServer = null;

            foreach (UIPropertyAddress address in _serverValues.Keys)
            {
                if (IsUnderRow(address.Component, host, key))
                    (droppedServer ??= []).Add(address);
            }

            if (droppedServer is not null)
            {
                for (var i = 0; i < droppedServer.Count; i++)
                    _ = _serverValues.Remove(droppedServer[i]);
            }
        }

        if (_rows.Count > 0)
        {
            List<UIComponentAddress>? droppedLists = null;

            foreach (UIComponentAddress list in _rows.Keys)
            {
                if (IsUnderRow(list, host, key))
                    (droppedLists ??= []).Add(list);
            }

            if (droppedLists is not null)
            {
                for (var i = 0; i < droppedLists.Count; i++)
                {
                    if (_rows.Remove(droppedLists[i]))
                        _ = _changedCollections.Add(droppedLists[i]);
                }
            }
        }

        if (_visibleRowsCache.Count > 0)
        {
            _ = _visibleRowsCache.Remove(host);

            List<UIComponentAddress>? droppedVisible = null;

            foreach (UIComponentAddress cached in _visibleRowsCache.Keys)
            {
                if (IsUnderRow(cached, host, key))
                    (droppedVisible ??= []).Add(cached);
            }

            if (droppedVisible is not null)
            {
                for (var i = 0; i < droppedVisible.Count; i++)
                    _ = _visibleRowsCache.Remove(droppedVisible[i]);
            }
        }

        if (_fields.Count > 0)
        {
            List<UIComponentAddress>? droppedFields = null;

            foreach (UIComponentAddress field in _fields.Keys)
            {
                if (IsUnderRow(field, host, key))
                    (droppedFields ??= []).Add(field);
            }

            if (droppedFields is not null)
            {
                for (var i = 0; i < droppedFields.Count; i++)
                {
                    if (_fields.Remove(droppedFields[i]))
                        _ = _changedValidations.Add(droppedFields[i]);
                }
            }
        }

        if (_openedRenames.Count > 0)
        {
            List<UIComponentAddress>? droppedRenames = null;

            foreach (UIComponentAddress rename in _openedRenames)
            {
                if (IsUnderRow(rename, host, key))
                    (droppedRenames ??= []).Add(rename);
            }

            if (droppedRenames is not null)
            {
                for (var i = 0; i < droppedRenames.Count; i++)
                    _ = _openedRenames.Remove(droppedRenames[i]);
            }
        }

        if (_expandedField is UIComponentAddress expanded && IsUnderRow(expanded, host, key))
        {
            _expandedField = null;
            _dialogsChanged = true;
        }

        if (_openContextMenu is UIComponentAddress openMenu && IsUnderRow(openMenu, host, key))
            _openContextMenu = null;
    }

    private void DropRowValuesNoLock(UIComponentAddress host, string? key)
    {
        if (key is not null)
        {
            DropSingleRowValuesNoLock(host, key);
            return;
        }

        if (!_rowKeysByHost.Remove(host, out HashSet<string>? keys))
            return;

        foreach (var rowKey in keys)
            DropSingleRowValuesNoLock(host, rowKey);
    }

    private void DropSingleRowValuesNoLock(UIComponentAddress host, string key)
    {
        if (!_valuesByRow.TryGetValue((host, key), out HashSet<UIPropertyAddress>? bucket) || bucket.Count == 0)
            return;

        UIPropertyAddress[] addresses = [.. bucket];

        for (var i = 0; i < addresses.Length; i++)
        {
            UIPropertyAddress address = addresses[i];
            _ = _redirectedTargets.Remove(address);

            if (RemoveValueEntryNoLock(address))
                _ = _changedProperties.Add(address);
        }
    }

    private bool IsUnderRow(UIComponentAddress component, UIComponentAddress host, string? key)
    {
        var keys = component.DynamicParameters;
        var hostDepth = View.Graph.GetItemScopes(host.Id).Count;

        return keys.Length > hostDepth
            && keys[hostDepth] is not null
            && HasRowKeyPrefix(keys, host.DynamicParameters)
            && (key is null || Equals(keys[hostDepth], key))
            && IsInHostSubtree(component.Id, host.Id);
    }

    private bool IsInHostSubtree(UIComponentId componentId, UIComponentId hostId)
    {
        for (UIComponentId? current = componentId; current is UIComponentId id && View.Graph.TryGet(id, out UIComponentNode? node); current = node.ParentId)
        {
            if (id.Equals(hostId))
                return true;
        }

        return false;
    }

    private UIClientField FieldNoLock(UIComponentAddress component)
    {
        if (!_fields.TryGetValue(component, out UIClientField? field))
        {
            field = new UIClientField();
            _fields.Add(component, field);
        }

        return field;
    }
}
