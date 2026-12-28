using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Serialization;

namespace NE.Standard.UI.Client;

public partial class UIClientPage
{
    private static readonly UIProperty[] NameProperties = [ITextBaseComponent.TitleProperty, IAccessibleNameComponent.AccessibleNameProperty, ITooltipComponent.TooltipTitleProperty, ITooltipComponent.TooltipProperty];

    /// <summary>The sub-entries a menu row shows now; empty where its host opens no submenus.</summary>
    internal IReadOnlyList<UIClientRow> SubmenuRows(UIComponentId hostId, object?[] rowKeys)
        => SubmenuOf(hostId) is UIComponentNode submenu ? RowList(submenu, rowKeys) : [];

    internal UIComponentNode? SubmenuOf(UIComponentId hostId)
        => View.Graph.TryGetSlot(hostId, UIComponentSlotKind.TemplateVariant, out UIComponentSlot? slot, MenuComponent.SubmenuTemplateKey)
            ? View.Graph.GetRequired(slot.RootComponentId)
            : null;

    private UIComponentNode? FooterOf(UIComponentId hostId)
        => View.Graph.GetRequired(hostId).TypeKey == MenuComponent.ComponentTypeKey
            && View.Graph.TryGetSlot(hostId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.Footer)
            && View.Graph.GetRequired(slot.RootComponentId) is UIComponentNode footer
            && footer.TypeKey == MenuComponent.ComponentTypeKey
            ? footer
            : null;

    /// <summary>The rows a host shows now, wrapped as handles.</summary>
    internal IReadOnlyList<UIClientRow> RowList(UIComponentNode host, object?[] rowKeys)
    {
        IReadOnlyList<UIClientRowEntry> entries = Rows(host.ComponentId, rowKeys);
        UIComponentNode? footer = FooterOf(host.ComponentId);
        IReadOnlyList<UIClientRowEntry> footerEntries = footer is not null ? Rows(footer.ComponentId, rowKeys) : [];
        UIClientRow[] rows = new UIClientRow[entries.Count + footerEntries.Count];

        for (var i = 0; i < entries.Count; i++)
            rows[i] = new UIClientRow(this, host, rowKeys, entries[i]);

        if (footer is not null)
        {
            for (var i = 0; i < footerEntries.Count; i++)
                rows[entries.Count + i] = new UIClientRow(this, footer, rowKeys, footerEntries[i]);
        }

        return rows;
    }

    /// <summary>The rows a host shows now, after client-side filtering and sorting.</summary>
    internal IReadOnlyList<UIClientRowEntry> Rows(UIComponentId hostId, object?[] rowKeys)
    {
        lock (_sync)
            return [.. ReadVisibleRowsNoLock(new UIComponentAddress(hostId, rowKeys))];
    }

    /// <summary>The sub-entry under a menu row with <paramref name="key"/>: a direct child first, else the one deeper sub-entry under it.</summary>
    internal UIClientRow FindSubmenuRow(UIComponentNode host, object?[] rowKeys, string parentKey, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var owner = $"Row '{parentKey}' of '{host.AuthoringId}'";

        if (SubmenuOf(host.ComponentId) is not UIComponentNode submenu)
            throw new InvalidOperationException($"{owner} shows no row '{key}'.");

        return FindRow(submenu, rowKeys, owner, key);
    }

    /// <summary>The row of <paramref name="host"/> with <paramref name="key"/>: a direct row first, else the one sub-entry with that key.</summary>
    internal UIClientRow FindRow(UIComponentNode host, object?[] rowKeys, string owner, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        foreach (UIClientRowEntry entry in Rows(host.ComponentId, rowKeys))
        {
            if (string.Equals(entry.Key, key, StringComparison.Ordinal))
                return new UIClientRow(this, host, rowKeys, entry);
        }

        UIComponentNode? footer = FooterOf(host.ComponentId);
        if (footer is not null)
        {
            foreach (UIClientRowEntry entry in Rows(footer.ComponentId, rowKeys))
            {
                if (string.Equals(entry.Key, key, StringComparison.Ordinal))
                    return new UIClientRow(this, footer, rowKeys, entry);
            }
        }

        List<UIClientRow> descendants = [];

        CollectSubmenuRows(host.ComponentId, rowKeys, key, descendants);
        if (footer is not null)
            CollectSubmenuRows(footer.ComponentId, rowKeys, key, descendants);

        if (descendants.Count == 1)
            return descendants[0];

        if (descendants.Count > 1)
            throw new InvalidOperationException($"{owner} shows {descendants.Count} sub-entries '{key}': reach one through its parent Row(key).");

        throw new InvalidOperationException($"{owner} shows no row '{key}'.");
    }

    private void CollectSubmenuRows(UIComponentId hostId, object?[] hostKeys, string key, List<UIClientRow> matches)
    {
        if (SubmenuOf(hostId) is not UIComponentNode submenu)
            return;

        foreach (UIClientRowEntry parent in Rows(hostId, hostKeys))
        {
            object?[] parentKeys = [.. hostKeys, parent.Key];

            foreach (UIClientRowEntry entry in Rows(submenu.ComponentId, parentKeys))
            {
                if (string.Equals(entry.Key, key, StringComparison.Ordinal))
                    matches.Add(new UIClientRow(this, submenu, parentKeys, entry));
            }

            CollectSubmenuRows(submenu.ComponentId, parentKeys, key, matches);
        }
    }

    /// <summary>
    /// The root a row is drawn with, as the list renders it: the variant its item's key property names, the fallback, a composite's
    /// <c>row</c>, else the template.
    /// </summary>
    internal UIComponentId RowTemplate(UIComponentId hostId, object?[] hostKeys, object? item)
    {
        lock (_sync)
            return RowTemplateNoLock(hostId, hostKeys, item);
    }

    private UIComponentId RowTemplateNoLock(UIComponentId hostId, object?[] hostKeys, object? item)
    {
        var keyProperty = ReadNoLock(hostId, hostKeys, ITemplatedComponent.TemplateKeyPropertyProperty) as string;
        var fallbackKey = ReadNoLock(hostId, hostKeys, ITemplatedComponent.FallbackTemplateKeyProperty) as string;
        UIComponentSlot? slot = null;

        if (ItemTemplateSelection.ResolveVariant(View.Graph, hostId, keyProperty, fallbackKey, item) is { } variant)
            _ = View.Graph.TryGetSlot(hostId, UIComponentSlotKind.TemplateVariant, out slot, variant);

        if (slot is null)
            _ = View.Graph.TryGetSlot(hostId, UIComponentSlotKind.TemplateVariant, out slot, TemplateNames.Row);

        if (slot is null && !View.Graph.TryGetSlot(hostId, UIComponentSlotKind.Template, out slot))
            throw new InvalidOperationException($"'{View.Graph.GetRequired(hostId).AuthoringId}' draws its rows with no template of its own.");

        return slot.RootComponentId;
    }

    /// <summary>
    /// Where a row's components are looked for: the host for a composite, whose cells stand in templates beside its <c>row</c>, else the
    /// root the row is drawn with.
    /// </summary>
    internal UIComponentId RowScope(UIComponentId hostId, object?[] hostKeys, object? item)
    {
        lock (_sync)
            return RowScopeNoLock(hostId, hostKeys, item);
    }

    internal UIComponentId RowScopeNoLock(UIComponentId hostId, object?[] hostKeys, object? item)
        => View.Graph.TryGetSlot(hostId, UIComponentSlotKind.TemplateVariant, out _, TemplateNames.Row) ? hostId : RowTemplateNoLock(hostId, hostKeys, item);

    /// <summary>Resolves a named composite template variant slot on <paramref name="hostId"/> for a row holding <paramref name="item"/>.</summary>
    internal UIClientComponent? RowCompositeSlot(UIComponentId hostId, object?[] rowKeys, object? item, string variantKey, string? variantKeyPropertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(variantKey);

        var effectiveKeyProperty = variantKeyPropertyName ?? ResolveDeclaredSlotKeyProperty(hostId, variantKey);
        var resolvedKey = ItemTemplateSelection.ResolveCompositeVariant(View.Graph, hostId, variantKey, effectiveKeyProperty, item);
        return View.Graph.TryGetSlot(hostId, UIComponentSlotKind.TemplateVariant, out UIComponentSlot? slot, resolvedKey)
            ? At(slot.RootComponentId, rowKeys)
            : null;
    }

    private string? ResolveDeclaredSlotKeyProperty(UIComponentId hostId, string variantKey)
    {
        var prefix = variantKey + ":";
        foreach (UIComponentSlot slot in View.Graph.GetRequired(hostId).Slots)
        {
            if (slot.Kind == UIComponentSlotKind.TemplateVariant
                && slot.KeyProperty is { Length: > 0 } keyProperty
                && slot.Key is { } key
                && (string.Equals(key, variantKey, StringComparison.Ordinal) || key.StartsWith(prefix, StringComparison.Ordinal)))
            {
                return keyProperty;
            }
        }

        return null;
    }

    /// <summary>Whether the property is bound to write back what the reader changes.</summary>
    internal bool WritesBack(UIComponentId componentId, UIProperty property)
        => BindingOf(componentId, property) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource or UIBindingMode.OnSubmit };

    /// <summary>The property and value choosing an option row writes back on <paramref name="host"/>, or null where it writes none.</summary>
    internal (UIProperty Property, object Value)? ChoiceWrite(UIComponentNode host, object?[] hostKeys, string key)
    {
        if (View.State.TryGetValue(host.ComponentId, ISelectableItemsComponent.SelectionModeProperty, out _))
        {
            UISelectionMode mode = Read(host.ComponentId, hostKeys, ISelectableItemsComponent.SelectionModeProperty) is UISelectionMode chosenMode
                ? chosenMode
                : UISelectionMode.None;

            return mode switch
            {
                UISelectionMode.One when WritesBack(host.ComponentId, ISelectedKeyComponent.SelectedKeyProperty) => (ISelectedKeyComponent.SelectedKeyProperty, key),
                UISelectionMode.Many when WritesBack(host.ComponentId, ISelectableItemsComponent.SelectedKeysProperty) => (ISelectableItemsComponent.SelectedKeysProperty, ToggleChosenKey(host.ComponentId, hostKeys, ISelectableItemsComponent.SelectedKeysProperty, key)),
                _ => null
            };
        }

        if (host.TypeKey == TabsViewComponent.ComponentTypeKey || host.TypeKey == ButtonGroupComponent.ComponentTypeKey || WritesBack(host.ComponentId, ISelectedKeyComponent.SelectedKeyProperty))
            return (ISelectedKeyComponent.SelectedKeyProperty, key);

        if (!View.State.TryGetValue(host.ComponentId, IInputComponent.IsReadOnlyProperty, out _) || !WritesBack(host.ComponentId, IInputComponent.ValueProperty))
            return null;

        if (!View.State.TryGetValue(host.ComponentId, MultiSelectComponent.MaxSelectedProperty, out _))
            return (IInputComponent.ValueProperty, key);

        return (IInputComponent.ValueProperty, ToggleChosenKey(host.ComponentId, hostKeys, IInputComponent.ValueProperty, key));
    }

    private string[] ToggleChosenKey(UIComponentId hostId, object?[] hostKeys, UIProperty property, string key)
    {
        List<string> chosen = [];

        if (Read(hostId, hostKeys, property) is IEnumerable current and not string)
        {
            foreach (var item in current)
            {
                if (item is string { Length: > 0 } existing)
                    chosen.Add(existing);
            }
        }

        if (!chosen.Remove(key))
            chosen.Add(key);

        return [.. chosen];
    }

    /// <summary>Whether the component raises a command on the event.</summary>
    internal bool HasEvent(UIComponentId componentId, string eventName)
        => View.Events.TryGet(new CompiledUIEventAddress(componentId, eventName), out _);

    /// <summary>The component with the authored id, in the rows the caller stands in.</summary>
    internal UIClientComponent Find(string id, UIComponentId? scope, object?[] rowKeys, object? rowItem = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (!View.Graph.TryGetComponentId(id, out UIComponentId componentId) || (scope is UIComponentId root && !IsWithin(componentId, root, rowKeys, rowItem)))
            throw new InvalidOperationException($"The page at '{Route}' has no component '{id}'{(scope is null ? string.Empty : " there")}.");

        return At(componentId, rowKeys);
    }

    private bool IsWithin(UIComponentId componentId, UIComponentId root, object?[] rowKeys, object? rowItem)
    {
        UIComponentId? directChild = null;

        for (UIComponentId? at = componentId; at is UIComponentId id; at = View.Graph.GetRequired(id).ParentId)
        {
            if (id.Equals(root))
                return directChild is null || IsWornByCompositeRow(root, directChild.Value, rowKeys, rowItem);

            directChild = id;
        }

        return false;
    }

    private bool IsWornByCompositeRow(UIComponentId root, UIComponentId directChild, object?[] rowKeys, object? rowItem)
    {
        if (rowKeys.Length != View.Graph.GetItemScopes(root).Count + 1 || !View.Graph.TryGetSlot(root, UIComponentSlotKind.TemplateVariant, out _, TemplateNames.Row))
            return true;

        UIComponentNode hostNode = View.Graph.GetRequired(root);
        var isTableOrGrid = hostNode.TypeKey == TableComponent.ComponentTypeKey || hostNode.TypeKey == "datagrid.grid";

        foreach (UIComponentSlot slot in hostNode.Slots)
        {
            if (slot.RootComponentId != directChild)
                continue;

            if (slot.Kind is not (UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant))
                return false;

            if (isTableOrGrid && slot.Key is { Length: > 0 } tableSlotKey)
            {
                if (string.Equals(tableSlotKey, "detail", StringComparison.Ordinal) || tableSlotKey.StartsWith("edit:", StringComparison.Ordinal))
                    return false;

                const string columnPrefix = UITableColumn.TemplatePrefix + ":";
                if (tableSlotKey.StartsWith(columnPrefix, StringComparison.Ordinal) && IsTableColumnHidden(root, rowKeys[..^1], tableSlotKey[columnPrefix.Length..]))
                    return false;
            }

            if (slot.KeyProperty is not { Length: > 0 } keyProperty || slot.Key is not { Length: > 0 } slotKey)
                return true;

            var colon = slotKey.IndexOf(':', StringComparison.Ordinal);
            var baseKey = colon < 0 ? slotKey : slotKey[..colon];

            return string.Equals(ItemTemplateSelection.ResolveCompositeVariant(View.Graph, root, baseKey, keyProperty, rowItem), slotKey, StringComparison.Ordinal);
        }

        return false;
    }

    private bool IsTableColumnHidden(UIComponentId hostId, object?[] hostKeys, string columnKey)
    {
        lock (_sync)
        {
            if (ReadNoLock(hostId, hostKeys, TableComponent.ColumnsProperty) is not IEnumerable columns)
                return false;

            foreach (var entry in columns)
            {
                if (entry is UITableColumn column)
                {
                    if (!string.Equals(column.Key, columnKey, StringComparison.Ordinal))
                        continue;

                    return column.Hidden || (column.HideBelow is UIResponsiveTier hideBelow && _responsiveTier < hideBelow);
                }

                if (entry is IReadOnlyDictionary<string, object?> wireColumn && ItemContext.TryReadProperty(wireColumn, nameof(UITableColumn.Key), out var wireKey) && string.Equals(wireKey as string, columnKey, StringComparison.Ordinal))
                {
                    if (ItemContext.TryReadProperty(wireColumn, nameof(UITableColumn.Hidden), out var hiddenRaw) && ResolveAtTierNoLock<bool>(hiddenRaw) is true)
                        return true;

                    if (ItemContext.TryReadProperty(wireColumn, nameof(UITableColumn.HideBelow), out var hideBelowRaw) && ResolveAtTierNoLock<UIResponsiveTier>(hideBelowRaw) is UIResponsiveTier wireHideBelow && _responsiveTier < wireHideBelow)
                        return true;

                    return false;
                }
            }

            return false;
        }
    }

    /// <summary>A handle to the component in as many of the caller's rows as it stands in; one deeper in a list is reached through its row.</summary>
    internal UIClientComponent At(UIComponentId componentId, object?[] rowKeys)
    {
        IReadOnlyList<UIComponentId> roots = View.Graph.GetItemScopes(componentId);
        UIComponentNode node = View.Graph.GetRequired(componentId);

        if (roots.Count > rowKeys.Length)
        {
            var host = View.Graph.GetRequired(HostOf(roots[rowKeys.Length])).AuthoringId;

            throw new InvalidOperationException($"'{node.AuthoringId}' stands in the rows of '{host}': reach it through that list's Row(key).");
        }

        return new UIClientComponent(this, node, rowKeys[..roots.Count]);
    }

    /// <summary>The one component bound to the path: a binding of its own on the root, or a row's binding relative to its item.</summary>
    internal UIClientComponent FindBoundTo(string path, UIComponentId? scope, object?[] rowKeys, object? rowItem = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var inRow = rowKeys.Length > 0;
        UIComponentId chosen;

        lock (_sync)
        {
            List<(UIComponentId Component, int Rank)> found = [];

            foreach (CompiledUIBinding binding in View.Bindings.All)
            {
                UIComponentId componentId = binding.Address.Component.Id;

                if ((scope is UIComponentId root && !IsWithin(componentId, root, rowKeys, rowItem)) || View.Graph.GetItemScopes(componentId).Count > rowKeys.Length)
                    continue;

                var dialogKey = EnclosingDialogKey(componentId);
                var openIndex = dialogKey is null ? -1 : _openDialogs.IndexOf(dialogKey);

                if (scope is null && dialogKey is not null && openIndex < 0)
                    continue;

                if (inRow && (!ReadsItem(binding) || CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters) != rowKeys.Length))
                    continue;

                if (!string.Equals(AuthoredPath(binding, componentId, inRow), path, StringComparison.Ordinal))
                    continue;

                var keys = rowKeys[..View.Graph.GetItemScopes(componentId).Count];
                var isPrimaryValue = binding.Kind == CompiledUIBindingKind.ComponentCollection || binding.Address.Property == IInputComponent.ValueProperty;
                var shown = IsShownInSubtreeNoLock(componentId, keys);
                var rank = (-CountOpenModalsAboveNoLock(openIndex, componentId) * 4) + (isPrimaryValue ? 2 : 0) + (shown ? 1 : 0);
                var updated = false;

                for (var i = 0; i < found.Count; i++)
                {
                    if (found[i].Component == componentId)
                    {
                        if (rank > found[i].Rank)
                            found[i] = (componentId, rank);

                        updated = true;
                        break;
                    }
                }

                if (!updated)
                    found.Add((componentId, rank));
            }

            chosen = SingleFound(found, path, "bound to");
        }

        return At(chosen, rowKeys);
    }

    /// <summary>The path the view bound: fixed indices materialized, a row's outer segments dropped, and a windowed source's window suffix stripped.</summary>
    private string AuthoredPath(CompiledUIBinding binding, UIComponentId componentId, bool inRow)
    {
        ReadOnlySpan<RecursivePathTemplatePart> parts = View.Templates.GetRequired(binding.TemplateId).Parsed.Parts;
        CompiledUIBindingParameter[] parameters = binding.Parameters;
        List<CompiledUIBindingParameter> slotParameters = [with(parameters.Length)];

        for (var i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].Kind != CompiledUIBindingParameterKind.Scope)
                slotParameters.Add(parameters[i]);
        }

        var startPart = 0;

        if (inRow)
        {
            var lastDynamicSlot = -1;

            for (var i = 0; i < slotParameters.Count; i++)
            {
                if (slotParameters[i].Kind == CompiledUIBindingParameterKind.Dynamic)
                    lastDynamicSlot = i;
            }

            if (lastDynamicSlot >= 0)
            {
                for (var i = 0; i < parts.Length; i++)
                {
                    if (parts[i].ParameterIndex == lastDynamicSlot)
                    {
                        startPart = i + 1;
                        break;
                    }
                }
            }

            if (startPart >= parts.Length)
                return ".";
        }

        StringBuilder builder = new();

        for (var i = startPart; i < parts.Length; i++)
        {
            RecursivePathTemplatePart part = parts[i];

            if (!part.IsParameter)
            {
                if (builder.Length > 0)
                    _ = builder.Append('.');

                _ = builder.Append(part.Segment.Property);
                continue;
            }

            CompiledUIBindingParameter parameter = slotParameters[part.ParameterIndex];
            _ = builder.Append(parameter.Kind == CompiledUIBindingParameterKind.Fixed && UIRowKeys.IsPathParameter(parameter.Value) ? PathSegment.ForParameter(parameter.Value).ToString() : "[]");
        }

        var formatted = builder.ToString();
        const string windowSuffix = "." + UIItemSourceBase.WindowProperty;

        return binding.Kind == CompiledUIBindingKind.ComponentCollection
            && View.State.TryGetValue(componentId, IItemsHostComponent.HostModeProperty, out CompiledUIPropertyValue? mode)
            && mode.Value is UIItemsHostMode.Windowed
            && formatted.EndsWith(windowSuffix, StringComparison.Ordinal)
            ? formatted[..^windowSuffix.Length]
            : formatted;
    }

    private int CountOpenModalsAboveNoLock(int openIndex, UIComponentId? candidateId = null)
    {
        var count = 0;

        for (var i = openIndex + 1; i < _openDialogs.Count; i++)
        {
            if (View.FindDialog(_openDialogs[i]) is { Modal: true })
                count++;
        }

        if (openIndex < 0
            && candidateId is UIComponentId id
            && _openDrawer is UISide openSide
            && IsSideDrawerNoLock(openSide)
            && (openSide == UISide.Right ? View.Options.RightDrawerModal : View.Options.LeftDrawerModal)
            && View.FindRegion(openSide == UISide.Right ? RegionNames.RightSide : RegionNames.LeftSide) is CompiledRegion drawerRegion
            && !StandsUnder(id, drawerRegion.RootComponentId))
        {
            count++;
        }

        return count;
    }

    /// <summary>The one highest-ranked candidate; none, or several tied at the top rank, is the test's mistake to hear about.</summary>
    private UIComponentId SingleFound(List<(UIComponentId Component, int Rank)> found, string what, string how)
    {
        if (found.Count == 0)
            throw new InvalidOperationException($"The page at '{Route}' has no component {how} '{what}'.");

        if (found.Count == 1)
            return found[0].Component;

        var bestRank = int.MinValue;

        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].Rank > bestRank)
                bestRank = found[i].Rank;
        }

        UIComponentId winner = default;
        var count = 0;

        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].Rank == bestRank)
            {
                winner = found[i].Component;
                count++;
            }
        }

        if (count == 1)
            return winner;

        List<string> ids = [with(count)];

        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].Rank == bestRank)
                ids.Add(View.Graph.GetRequired(found[i].Component).AuthoringId);
        }

        throw new InvalidOperationException($"The page at '{Route}' has {count} components {how} '{what}' ({string.Join(", ", ids)}): find one by its id.");
    }

    /// <summary>The one component a reader knows by the name: its title, accessible name or tooltip, as written or as shown.</summary>
    internal UIClientComponent FindNamed(string name, UIComponentId? scope, object?[] rowKeys, object? rowItem = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        UIComponentId chosen;

        lock (_sync)
        {
            List<(UIComponentId Component, int Rank)> found = [];

            foreach (UIComponentNode node in View.Graph.All)
            {
                if ((scope is UIComponentId root && !IsWithin(node.ComponentId, root, rowKeys, rowItem)) || View.Graph.GetItemScopes(node.ComponentId).Count > rowKeys.Length)
                    continue;

                var dialogKey = EnclosingDialogKey(node.ComponentId);
                var openIndex = dialogKey is null ? -1 : _openDialogs.IndexOf(dialogKey);

                if (scope is null && dialogKey is not null && openIndex < 0)
                    continue;

                var keys = rowKeys[..View.Graph.GetItemScopes(node.ComponentId).Count];

                foreach (UIProperty property in NameProperties)
                {
                    (var value, var translatable) = ReadWithTranslatableNoLock(node.ComponentId, keys, property);

                    if (value is not null && (string.Equals(WrittenName(value), name, StringComparison.Ordinal) || string.Equals(Words(value, translatable), name, StringComparison.Ordinal)))
                    {
                        var shown = IsShownInSubtreeNoLock(node.ComponentId, keys);
                        var isControl = node.TypeKey is not "standard.text" and not "standard.paragraph";
                        var rank = (shown ? 20_000 : 0) - (CountOpenModalsAboveNoLock(openIndex, node.ComponentId) * 2) + (isControl ? 1 : 0);
                        found.Add((node.ComponentId, rank));
                        break;
                    }
                }
            }

            chosen = SingleFound(found, name, "named");
        }

        return At(chosen, rowKeys);
    }

    private static string? WrittenName(object value)
        => value switch
        {
            string text => text,
            UIPhrase phrase => phrase.Key,
            IReadOnlyDictionary<string, object?> wirePhrase when CompiledViewWireSerializer.CoerceWireValue(typeof(UIPhrase), wirePhrase) is UIPhrase coerced => coerced.Key,
            _ => value.ToString()
        };
}
