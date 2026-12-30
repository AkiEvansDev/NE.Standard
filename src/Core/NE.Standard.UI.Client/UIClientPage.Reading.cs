using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Serialization;

namespace NE.Standard.UI.Client;

public partial class UIClientPage
{
    private static readonly ConcurrentDictionary<Type, MethodInfo?> CustomResponsiveResolvers = [];
    private static readonly ConcurrentDictionary<Type, Type?> ResponsiveTargetTypes = [];

    /// <summary>A property's value as the page holds it at a component in the rows <paramref name="rowKeys"/> name.</summary>
    internal object? Read(UIComponentId componentId, object?[] rowKeys, UIProperty property)
    {
        lock (_sync)
            return ReadNoLock(componentId, rowKeys, property);
    }

    internal string? Text(UIComponentId componentId, object?[] rowKeys, UIProperty property)
    {
        object? value;
        bool translatable;

        lock (_sync)
            (value, translatable) = ReadWithTranslatableNoLock(componentId, rowKeys, property);

        return Words(value, translatable);
    }

    /// <summary>
    /// What was sent or written to the address, else what the binding reads off the row's item, else the view's own value; a bound
    /// property holding nothing shows its fallback, as on the page.
    /// </summary>
    private object? ReadNoLock(UIComponentId componentId, object?[] rowKeys, UIProperty property)
        => ReadWithTranslatableNoLock(componentId, rowKeys, property).Value;

    private (object? Value, bool Translatable) ReadWithTranslatableNoLock(UIComponentId componentId, object?[] rowKeys, UIProperty property)
    {
        _ = View.State.TryGetValue(componentId, property, out CompiledUIPropertyValue? compiled);
        var translatable = compiled is { IsTranslatable: true, IsContent: false };
        CompiledUIBinding? binding = BindingOf(componentId, property);
        UIPropertyAddress exactAddress = new(new UIComponentAddress(componentId, rowKeys), property);

        if (_values.TryGetValue(exactAddress, out var held))
        {
            if (_contentValues.Contains(exactAddress) || _redirectedTargets.Contains(exactAddress))
                translatable = false;

            return (held ?? binding?.TargetFallbackValue, translatable);
        }

        if (rowKeys.Length > 0 && binding is not null && TryBuildPushedRowKeys(binding.Parameters, rowKeys, out var pushedKeys))
        {
            UIPropertyAddress prefixAddress = new(new UIComponentAddress(componentId, pushedKeys), property);
            if (_values.TryGetValue(prefixAddress, out held))
            {
                if (_contentValues.Contains(prefixAddress) || _redirectedTargets.Contains(prefixAddress))
                    translatable = false;

                return (held ?? binding.TargetFallbackValue, translatable);
            }
        }

        if (binding is null)
        {
            var staticValue = View.Interactions.TryGetFirstPaintValue(new UIPropertyAddress(componentId, property), out var painted) ? painted : compiled?.Value;
            return (staticValue, translatable);
        }

        if (ReadsItem(binding) && TryReadItemValueNoLock(binding, componentId, rowKeys, out var value, out var scopeItem))
        {
            if (IsContentItem(scopeItem))
                translatable = false;

            return (CompiledViewWireSerializer.CoerceWireValue(binding.TargetValueType, value) ?? binding.TargetFallbackValue, translatable);
        }

        return (binding.TargetFallbackValue, translatable);
    }

    internal static bool TryBuildPushedRowKeys(CompiledUIBindingParameter[] parameters, object?[] rowKeys, out object?[] pushedKeys)
    {
        var boundDepth = CompiledUIBindingParameterResolver.CountDynamic(parameters);
        var scopeCount = CompiledUIBindingParameterResolver.CountScope(parameters);

        if (boundDepth > rowKeys.Length || (boundDepth == rowKeys.Length && scopeCount == 0))
        {
            pushedKeys = [];
            return false;
        }

        if (boundDepth == 0)
        {
            pushedKeys = [];
            return true;
        }

        if (scopeCount == 0)
        {
            pushedKeys = rowKeys[..boundDepth];
            return true;
        }

        pushedKeys = new object?[boundDepth];
        var keyIndex = 0;

        for (var i = 0; i < parameters.Length; i++)
        {
            CompiledUIBindingParameterKind kind = parameters[i].Kind;

            if (kind == CompiledUIBindingParameterKind.Dynamic)
            {
                pushedKeys[keyIndex] = rowKeys[keyIndex];
                keyIndex++;
            }
            else if (kind == CompiledUIBindingParameterKind.Scope)
            {
                pushedKeys[keyIndex++] = null;
            }
        }

        return true;
    }

    private static bool IsContentItem(object? item)
        => item is IContentItem { IsContent: true }
            || (item is IReadOnlyDictionary<string, object?> && ItemContext.TryReadProperty(item, nameof(IContentItem.IsContent), out var contentFlag) && contentFlag is true);

    /// <summary>The binding a property takes its value from: its own, or a list's collection binding for its items.</summary>
    private CompiledUIBinding? BindingOf(UIComponentId componentId, UIProperty property)
    {
        if (View.Bindings.TryGetProperty(new UIPropertyAddress(componentId, property), out CompiledUIBinding? binding))
            return binding;

        return property == IItemsComponent.ItemsProperty && View.Bindings.TryGetCollection(componentId, out binding) ? binding : null;
    }

    private bool ReadsItem(CompiledUIBinding binding)
    {
        if (View.Sources.GetRequired(binding.SourceId).Kind == CompiledUIBindingSourceKind.ComponentItems)
            return true;

        foreach (CompiledUIBindingParameter parameter in binding.Parameters)
        {
            if (parameter.Kind == CompiledUIBindingParameterKind.Dynamic)
                return true;
        }

        return false;
    }

    /// <summary>A bound value read off the items in scope, innermost first, as the page reads a row's binding off its item.</summary>
    private bool TryReadItemValueNoLock(CompiledUIBinding binding, UIComponentId componentId, object?[] rowKeys, out object? value, out object? scopeItem)
    {
        value = null;
        scopeItem = null;

        List<UIDynamicParameterScope> scopes = ScopesNoLock(componentId, rowKeys);

        if (scopes.Count == 0 || !TryResolveDynamicScopeItem(scopes, binding.Parameters, out var hasDynamic, out var dynamicScopeItem))
            return false;

        CompiledUIBindingTemplate template = View.Templates.GetRequired(binding.TemplateId);

        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            if (new ItemContext(scopes[i].Item).TryResolveBindingTemplate(template, binding.Parameters, scopes, out value))
            {
                scopeItem = hasDynamic ? dynamicScopeItem : scopes[i].Item;
                return true;
            }
        }

        scopeItem = hasDynamic ? dynamicScopeItem : scopes[^1].Item;
        return true;
    }

    /// <summary>The rows a component stands in, outermost first: each row template's root, the row's key, and the item the row holds.</summary>
    private List<UIDynamicParameterScope> ScopesNoLock(UIComponentId componentId, object?[] rowKeys)
    {
        IReadOnlyList<UIComponentId> roots = View.Graph.GetItemScopes(componentId);
        List<UIDynamicParameterScope> scopes = [with(roots.Count)];

        for (var i = 0; i < roots.Count && i < rowKeys.Length; i++)
        {
            var key = rowKeys[i] as string ?? Convert.ToString(rowKeys[i], CultureInfo.InvariantCulture) ?? string.Empty;
            UIComponentId host = HostOf(roots[i]);
            var item = TryGetSourceRowNoLock(new UIComponentAddress(host, rowKeys[..i]), key, out UIClientRowEntry? row) ? row.Item : null;

            scopes.Add(new UIDynamicParameterScope(roots[i], key, item));
        }

        return scopes;
    }

    /// <summary>The list a row template belongs to.</summary>
    private UIComponentId HostOf(UIComponentId root)
        => View.Graph.GetRequired(root).ParentId ?? throw new InvalidOperationException($"Row template '{View.Graph.GetRequired(root).AuthoringId}' has no list.");

    private static bool TryResolveDynamicScopeItem(List<UIDynamicParameterScope> scopes, CompiledUIBindingParameter[] parameters, out bool hasDynamic, out object? scopeItem)
    {
        hasDynamic = false;
        scopeItem = null;

        for (var i = 0; i < parameters.Length; i++)
        {
            CompiledUIBindingParameter parameter = parameters[i];

            if (parameter.Kind != CompiledUIBindingParameterKind.Dynamic)
                continue;

            if (parameter.ComponentId is not { IsEmpty: false } scopeId || !TryFindParameterScope(scopes, scopeId, out UIDynamicParameterScope matched))
                return false;

            hasDynamic = true;
            scopeItem = matched.Item;
        }

        return true;
    }

    private static bool TryFindParameterScope(List<UIDynamicParameterScope> scopes, UIComponentId scopeId, out UIDynamicParameterScope matched)
    {
        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            if (scopes[i].ComponentId.Equals(scopeId))
            {
                matched = scopes[i];
                return true;
            }
        }

        matched = default;
        return false;
    }

    /// <summary>Whether a reader sees the component: it, and every ancestor, is not collapsed or hidden, its rows exist, and a dialog it stands in is open.</summary>
    internal bool IsShown(UIComponentId componentId, object?[] rowKeys)
    {
        lock (_sync)
            return IsShownNoLock(componentId, rowKeys);
    }

    private bool IsShownNoLock(UIComponentId componentId, object?[] rowKeys)
        => (EnclosingDialogKey(componentId) is not string dialog || _openDialogs.Contains(dialog))
            && IsShownInSubtreeNoLock(componentId, rowKeys);

    private string? EnclosingDialogKey(UIComponentId componentId)
    {
        UIComponentId root = componentId;

        while (View.Graph.GetRequired(root).ParentId is UIComponentId parent)
            root = parent;

        foreach (CompiledDialog dialog in View.Dialogs)
        {
            if (dialog.RootComponentId.Equals(root))
                return dialog.Key;
        }

        return null;
    }

    private bool IsShownInSubtreeNoLock(UIComponentId componentId, object?[] rowKeys)
    {
        for (UIComponentNode? node = View.Graph.GetRequired(componentId); node is not null; node = node.ParentId is UIComponentId parent ? View.Graph.GetRequired(parent) : null)
        {
            var keys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(node.ComponentId).Count)];

            if (ResolveAtTierNoLock<UIVisibility>(ReadNoLock(node.ComponentId, keys, IVisualComponent.VisibilityProperty)) is UIVisibility.Collapsed or UIVisibility.Hidden)
                return false;

            if (node.ParentId is UIComponentId parentId)
            {
                UIComponentNode parentNode = View.Graph.GetRequired(parentId);
                var parentKeys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(parentId).Count)];
                UIComponentSlot? owningSlot = FindDirectSlot(parentNode, node.ComponentId);

                if (owningSlot is { Kind: UIComponentSlotKind.EmptyTemplate })
                {
                    if (ResolveAtTierNoLock<bool>(ReadNoLock(parentId, parentKeys, IEmptyStateComponent.ShowEmptyTemplateProperty)) is false
                        || ReadVisibleRowsNoLock(new UIComponentAddress(parentId, parentKeys)).Count > 0)
                    {
                        return false;
                    }
                }
                else if (owningSlot is { Kind: UIComponentSlotKind.ContextMenu })
                {
                    if (_openContextMenu != new UIComponentAddress(parentId, parentKeys) || !CanShowContextMenuOnOwnerNoLock(parentId, parentKeys))
                        return false;
                }
                else if (parentNode.TypeKey == FlyoutComponent.ComponentTypeKey
                    && owningSlot is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Content }
                    && ResolveAtTierNoLock<bool>(ReadNoLock(parentId, parentKeys, FlyoutComponent.IsOpenProperty)) is not true)
                {
                    return false;
                }
                else if (parentNode.TypeKey == ExpanderComponent.ComponentTypeKey
                    && (owningSlot is null || owningSlot is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Content })
                    && ResolveAtTierNoLock<bool>(ReadNoLock(parentId, parentKeys, ExpanderComponent.ExpandedProperty)) is false)
                {
                    return false;
                }
                else if (parentNode.TypeKey == CollapsiblePanelComponent.ComponentTypeKey
                    && (owningSlot is null || owningSlot is { Kind: UIComponentSlotKind.Region, Key: RegionNames.Content })
                    && !IsCollapsiblePanelOpenNoLock(parentNode, parentKeys))
                {
                    return false;
                }
                else if (parentNode.TypeKey == TabsComponent.ComponentTypeKey
                    && owningSlot is { Kind: UIComponentSlotKind.Region }
                    && TabRegionNames.TryGetTabKey(owningSlot.Key, out var tabKey)
                    && !string.Equals(ResolveActiveTabKeyNoLock(parentNode, parentKeys), tabKey, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            else if (TryGetRegionSide(node.ComponentId, out UISide regionSide) && IsSideDrawerNoLock(regionSide) && _openDrawer != regionSide)
            {
                return false;
            }
        }

        foreach (UIDynamicParameterScope scope in ScopesNoLock(componentId, rowKeys))
        {
            if (scope.Item is null)
                return false;

            if (scope.Item is IMenuItemModel entry && ResolveAtTierNoLock<UIVisibility>(entry.Visibility) is UIVisibility.Collapsed or UIVisibility.Hidden)
                return false;

            if (scope.Item is ITextBaseModel textEntry && ResolveAtTierNoLock<UIVisibility>(textEntry.Visibility) is UIVisibility.Collapsed or UIVisibility.Hidden)
                return false;

            if (scope.Item is IReadOnlyDictionary<string, object?> && ItemContext.TryReadProperty(scope.Item, nameof(IMenuItemModel.Visibility), out var visibility) && ResolveAtTierNoLock<UIVisibility>(visibility) is UIVisibility.Collapsed or UIVisibility.Hidden)
                return false;
        }

        return true;
    }

    internal static UIComponentSlot? FindDirectSlot(UIComponentNode parentNode, UIComponentId childId)
    {
        UIComponentSlot[] slots = parentNode.Slots;
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].RootComponentId == childId)
                return slots[i];
        }

        return null;
    }

    internal bool CanShowContextMenuOnOwnerNoLock(UIComponentId ownerId, object?[] ownerKeys)
    {
        if (ResolveAtTierNoLock<bool>(ReadNoLock(ownerId, ownerKeys, IVisualComponent.ShowContextMenuProperty)) is false
            || ResolveAtTierNoLock<bool>(ReadNoLock(ownerId, ownerKeys, IItemAbilitiesComponent.CanShowContextMenuProperty)) is false)
        {
            return false;
        }

        List<UIDynamicParameterScope> scopes = ScopesNoLock(ownerId, ownerKeys);
        if (scopes.Count > 0 && scopes[^1].ComponentId == ownerId)
        {
            var item = scopes[^1].Item;
            if (item is IItemAbilitiesModel { CanShowContextMenu: false })
                return false;

            if (item is IReadOnlyDictionary<string, object?> && ItemContext.TryReadProperty(item, nameof(IItemAbilitiesModel.CanShowContextMenu), out var canShow) && ResolveAtTierNoLock<bool>(canShow) is false)
                return false;
        }

        return true;
    }

    internal bool IsCollapsiblePanelOpenNoLock(UIComponentNode panelNode, object?[] panelKeys)
    {
        UIPropertyAddress address = new(new UIComponentAddress(panelNode.ComponentId, panelKeys), ICollapsibleComponent.ExpandedProperty);
        if (_values.TryGetValue(address, out var explicitValue))
            return ResolveAtTierNoLock<bool>(explicitValue) is not false;

        if (ResolveAtTierNoLock<bool>(ReadNoLock(panelNode.ComponentId, panelKeys, ICollapsibleComponent.ShowCollapseToggleProperty)) is true
            && panelNode.HasAuthoredId
            && Store.Get(panelNode.AuthoringId, "collapsed") is string stored)
        {
            return !string.Equals(stored, "true", StringComparison.Ordinal);
        }

        return ResolveAtTierNoLock<bool>(ReadNoLock(panelNode.ComponentId, panelKeys, ICollapsibleComponent.ExpandedProperty)) is not false;
    }

    private string? ResolveActiveTabKeyNoLock(UIComponentNode tabsNode, object?[] tabsKeys)
    {
        var selected = ReadNoLock(tabsNode.ComponentId, tabsKeys, ISelectedKeyComponent.SelectedKeyProperty) switch
        {
            string text => text,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            { } other => other.ToString(),
            null => null
        };
        string? firstShown = null;
        UIComponentSlot[] slots = tabsNode.Slots;

        for (var i = 0; i < slots.Length; i++)
        {
            UIComponentSlot slot = slots[i];
            if (slot.Kind != UIComponentSlotKind.Region
                || slot.Key is not { } name
                || !name.StartsWith(TabCaptionRegionPrefix, StringComparison.Ordinal)
                || ResolveAtTierNoLock<UIVisibility>(ReadNoLock(slot.RootComponentId, tabsKeys, IVisualComponent.VisibilityProperty)) is UIVisibility.Collapsed or UIVisibility.Hidden)
            {
                continue;
            }

            var key = name[TabCaptionRegionPrefix.Length..];
            if (!string.IsNullOrEmpty(selected) && string.Equals(key, selected, StringComparison.Ordinal))
                return key;

            firstShown ??= key;
        }

        return firstShown;
    }

    internal bool TryGetRegionSide(UIComponentId rootId, out UISide side)
    {
        foreach (CompiledRegion region in View.Regions)
        {
            if (region.RootComponentId != rootId)
                continue;

            if (string.Equals(region.Key, RegionNames.LeftSide, StringComparison.Ordinal))
            {
                side = UISide.Left;
                return true;
            }

            if (string.Equals(region.Key, RegionNames.RightSide, StringComparison.Ordinal))
            {
                side = UISide.Right;
                return true;
            }
        }

        side = default;
        return false;
    }

    /// <summary>A plain or responsive value resolved at the page's current <see cref="ResponsiveTier"/>.</summary>
    private T? ResolveAtTierNoLock<T>(object? value) where T : struct
    {
        if (value is T plain)
            return plain;

        if (value is UIResponsive<T> responsive)
            return responsive.Resolve(_responsiveTier);

        if (value is IReadOnlyDictionary<string, object?> && CompiledViewWireSerializer.CoerceWireValue(typeof(UIResponsive<T>), value) is UIResponsive<T> coercedResponsive)
            return coercedResponsive.Resolve(_responsiveTier);

        return value is not null && RecursiveValueCoercion.TryCoerce(value, out T coercedPlain) ? coercedPlain : null;
    }

    /// <summary>Whether a reader can act on the component: neither it nor an ancestor is disabled or loading.</summary>
    internal bool IsEnabled(UIComponentId componentId, object?[] rowKeys)
    {
        lock (_sync)
            return IsEnabledNoLock(componentId, rowKeys);
    }

    private bool IsEnabledNoLock(UIComponentId componentId, object?[] rowKeys)
    {
        for (UIComponentNode? node = View.Graph.GetRequired(componentId); node is not null; node = node.ParentId is UIComponentId parent ? View.Graph.GetRequired(parent) : null)
        {
            var keys = rowKeys[..Math.Min(rowKeys.Length, View.Graph.GetItemScopes(node.ComponentId).Count)];

            if (ResolveAtTierNoLock<bool>(ReadNoLock(node.ComponentId, keys, IVisualComponent.EnabledProperty)) is false)
                return false;

            if (ResolveAtTierNoLock<bool>(ReadNoLock(node.ComponentId, keys, IVisualComponent.LoadingProperty)) is true)
                return false;
        }

        foreach (UIDynamicParameterScope scope in ScopesNoLock(componentId, rowKeys))
        {
            if (scope.Item is IMenuItemModel entry && (ResolveAtTierNoLock<bool>(entry.Enabled) is false || entry.Kind is UIMenuItemKind.Header or UIMenuItemKind.Separator))
                return false;

            if (scope.Item is ITextBaseModel textEntry && ResolveAtTierNoLock<bool>(textEntry.Enabled) is false)
                return false;

            if (scope.Item is IReadOnlyDictionary<string, object?>
                && ((ItemContext.TryReadProperty(scope.Item, nameof(IMenuItemModel.Enabled), out var enabled) && ResolveAtTierNoLock<bool>(enabled) is false)
                    || (ItemContext.TryReadProperty(scope.Item, nameof(IMenuItemModel.Kind), out var kind) && ResolveAtTierNoLock<UIMenuItemKind>(kind) is UIMenuItemKind.Header or UIMenuItemKind.Separator)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Resolves a <see cref="UIResponsive{T}"/> value at the page's current <see cref="ResponsiveTier"/> when <typeparamref name="T"/> matches the inner value type.</summary>
    internal bool TryResolveResponsive<T>(object raw, out T? resolved)
    {
        UIResponsiveTier tier = ResponsiveTier;
        var unwrapped = raw switch
        {
            UIResponsive<bool> value => value.Resolve(tier),
            UIResponsive<int> value => value.Resolve(tier),
            UIResponsive<double> value => value.Resolve(tier),
            UIResponsive<UIVisibility> value => value.Resolve(tier),
            UIResponsive<UIOrientation> value => value.Resolve(tier),
            UIResponsive<UISize> value => value.Resolve(tier),
            UIResponsive<UIAlignment> value => value.Resolve(tier),
            UIResponsive<UIFieldBoxAlignment> value => value.Resolve(tier),
            UIResponsive<UIThickness> value => value.Resolve(tier),
            UIResponsive<UICornerRadius> value => value.Resolve(tier),
            UIResponsive<UIAspectRatio> value => value.Resolve(tier),
            UIResponsive<UILayoutLength> value => value.Resolve(tier),
            UIResponsive<UIGridPlacement> value => value.Resolve(tier),
            UIResponsive<UIGridUnit> value => value.Resolve(tier),
            UIResponsive<UIItemsLayoutType> value => value.Resolve(tier),
            UIResponsive<UIMenuDisplay> value => value.Resolve(tier),
            _ => TryResolveCustomResponsive<T>(raw, tier)
        };

        if (unwrapped is T typed)
        {
            resolved = typed;
            return true;
        }

        resolved = default;
        return false;
    }

    private static object? TryResolveCustomResponsive<T>(object raw, UIResponsiveTier tier)
    {
        Type type = raw.GetType();

        if (type.IsValueType && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(UIResponsive<>))
        {
            MethodInfo? method = CustomResponsiveResolvers.GetOrAdd(type, static responsiveType => responsiveType.GetMethod(nameof(UIResponsive<>.Resolve), [typeof(UIResponsiveTier)]));
            return method?.Invoke(raw, [tier]);
        }

        if (HasResponsiveBaseKey(raw)
            && ResponsiveTargetTypes.GetOrAdd(typeof(T), CreateResponsiveTargetType) is Type targetResponsiveType
            && RecursiveValueCoercion.TryCoerce(raw, targetResponsiveType, out var coercedResponsive)
            && coercedResponsive is not null)
        {
            MethodInfo? method = CustomResponsiveResolvers.GetOrAdd(targetResponsiveType, static responsiveType => responsiveType.GetMethod(nameof(UIResponsive<>.Resolve), [typeof(UIResponsiveTier)]));
            return method?.Invoke(coercedResponsive, [tier]);
        }

        return null;
    }

    private static bool HasResponsiveBaseKey(object raw)
    {
        if (raw is IReadOnlyDictionary<string, object?> readOnly)
            return readOnly.ContainsKey("base") || readOnly.ContainsKey("Base");

        if (raw is IDictionary<string, object?> mutable)
            return mutable.ContainsKey("base") || mutable.ContainsKey("Base");

        if (raw is JsonElement { ValueKind: JsonValueKind.Object } jsonObject)
            return jsonObject.TryGetProperty("base", out _) || jsonObject.TryGetProperty("Base", out _);

        return false;
    }

    private static Type? CreateResponsiveTargetType(Type targetType)
    {
        Type inner = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (!inner.IsValueType || (inner.IsGenericType && inner.GetGenericTypeDefinition() == typeof(UIResponsive<>)))
            return null;

        return typeof(UIResponsive<>).MakeGenericType(inner);
    }
}
