using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Rendering;

namespace NE.Standard.UI.Web.Hosting;

/// <summary>
/// Splits a view's required assets into eager first-paint assets and deferred add-on bundles whose component types appear only
/// inside inert deferred templates (dialogs, closed flyouts, and inactive tab pages).
/// </summary>
internal static class WebViewAssetFilter
{
    private const string TabCaptionPrefix = "tab-caption:";
    private const string TabPagePrefix = "tab-page:";

    public static (IReadOnlyList<WebAssetDescriptor> Eager, IReadOnlyList<WebAssetDescriptor> Deferred) Filter(IReadOnlyList<WebAssetDescriptor> all, UIViewResolution resolution, IWebRenderValues? values)
    {
        ArgumentNullException.ThrowIfNull(all);
        ArgumentNullException.ThrowIfNull(resolution);

        CompiledView view = resolution.View;
        var hasScopedInView = false;

        for (var i = 0; i < all.Count; i++)
        {
            WebAssetDescriptor candidate = all[i];

            if (candidate.RequiredComponentTypes is { } required && view.UsesAnyComponentType(required))
            {
                hasScopedInView = true;
                break;
            }
        }

        if (!hasScopedInView)
            return (FilterEagerOnly(all, view), []);

        HashSet<string> liveTypes = GatherLiveComponentTypes(resolution, values);
        List<WebAssetDescriptor>? eager = null;
        List<WebAssetDescriptor>? deferred = null;

        for (var i = 0; i < all.Count; i++)
        {
            WebAssetDescriptor asset = all[i];
            var includeEager = asset.RequiredComponentTypes is null
                || asset.Kind is not (UIWebAssetKind.Css or UIWebAssetKind.JavaScript)
                ? asset.RequiredComponentTypes is null || view.UsesAnyComponentType(asset.RequiredComponentTypes)
                : ContainsAny(liveTypes, asset.RequiredComponentTypes);

            if (!includeEager)
            {
                if (eager is null)
                {
                    eager = [with(all.Count - 1)];

                    for (var j = 0; j < i; j++)
                        eager.Add(all[j]);
                }

                if (asset.RequiredComponentTypes is not null && view.UsesAnyComponentType(asset.RequiredComponentTypes))
                    (deferred ??= []).Add(asset);

                continue;
            }

            eager?.Add(asset);
        }

        return (eager ?? all, (IReadOnlyList<WebAssetDescriptor>?)deferred ?? []);
    }

    private static IReadOnlyList<WebAssetDescriptor> FilterEagerOnly(IReadOnlyList<WebAssetDescriptor> all, CompiledView view)
    {
        List<WebAssetDescriptor>? filtered = null;

        for (var i = 0; i < all.Count; i++)
        {
            WebAssetDescriptor asset = all[i];
            var include = asset.RequiredComponentTypes is null || view.UsesAnyComponentType(asset.RequiredComponentTypes);

            if (!include)
            {
                if (filtered is null)
                {
                    filtered = [with(all.Count - 1)];

                    for (var j = 0; j < i; j++)
                        filtered.Add(all[j]);
                }

                continue;
            }

            filtered?.Add(asset);
        }

        return filtered ?? all;
    }

    private static bool ContainsAny(HashSet<string> liveTypes, IReadOnlyList<string> requiredTypes)
    {
        for (var i = 0; i < requiredTypes.Count; i++)
        {
            if (liveTypes.Contains(requiredTypes[i]))
                return true;
        }

        return false;
    }

    private static HashSet<string> GatherLiveComponentTypes(UIViewResolution resolution, IWebRenderValues? values)
    {
        CompiledView view = resolution.View;
        HashSet<string> liveTypes = [with(StringComparer.Ordinal)];
        HashSet<UIComponentId> visited = [];
        Stack<UIComponentId> stack = new();

        for (var i = 0; i < view.Regions.Length; i++)
            stack.Push(view.Regions[i].RootComponentId);

        while (stack.Count > 0)
        {
            UIComponentId currentId = stack.Pop();

            if (!visited.Add(currentId))
                continue;

            UIComponentNode node = view.Graph.GetRequired(currentId);
            _ = liveTypes.Add(node.TypeKey);

            for (var i = 0; i < node.Children.Length; i++)
                stack.Push(node.Children[i]);

            if (node.Slots.Length == 0)
                continue;

            var inItemTemplate = view.Graph.GetItemScopes(currentId).Count > 0;
            var deferFlyoutContent = !inItemTemplate
                && string.Equals(node.TypeKey, FlyoutComponent.ComponentTypeKey, StringComparison.Ordinal)
                && !IsFlyoutOpenOnFirstPaint(view, currentId, values);
            var selectedTab = !inItemTemplate && string.Equals(node.TypeKey, TabsComponent.ComponentTypeKey, StringComparison.Ordinal)
                ? TryResolveSelectedTab(resolution, node, values)
                : null;

            for (var i = 0; i < node.Slots.Length; i++)
            {
                UIComponentSlot slot = node.Slots[i];

                if (deferFlyoutContent && slot.Kind == UIComponentSlotKind.Region && string.Equals(slot.Key, RegionNames.Content, StringComparison.Ordinal))
                    continue;

                if (selectedTab is not null
                    && slot.Kind == UIComponentSlotKind.Region
                    && slot.Key is { } slotKey
                    && slotKey.StartsWith(TabPagePrefix, StringComparison.Ordinal)
                    && !slotKey.AsSpan(TabPagePrefix.Length).Equals(selectedTab.AsSpan(), StringComparison.Ordinal))
                {
                    continue;
                }

                stack.Push(slot.RootComponentId);
            }
        }

        return liveTypes;
    }

    private static bool IsFlyoutOpenOnFirstPaint(CompiledView view, UIComponentId componentId, IWebRenderValues? values)
    {
        if (!view.State.TryGetValue(componentId, FlyoutComponent.IsOpenProperty, out CompiledUIPropertyValue? openState))
            return false;

        if (!openState.IsBind)
            return openState.Value is true;

        return values is not null
            && values.TryGetValue(new UIPropertyAddress(componentId, FlyoutComponent.IsOpenProperty), out var boundValue)
            && boundValue is true;
    }

    private static string? TryResolveSelectedTab(UIViewResolution resolution, UIComponentNode node, IWebRenderValues? values)
    {
        List<string> tabKeys = [];

        for (var i = 0; i < node.Slots.Length; i++)
        {
            UIComponentSlot slot = node.Slots[i];

            if (slot.Kind == UIComponentSlotKind.Region && slot.Key is { } key && key.StartsWith(TabCaptionPrefix, StringComparison.Ordinal))
                tabKeys.Add(key[TabCaptionPrefix.Length..]);
        }

        if (tabKeys.Count == 0)
            return null;

        CompiledView view = resolution.View;

        if (TryReadStringProperty(view, node.ComponentId, IAddressKeyComponent.AddressKeyProperty, values, out var addressKey, out var addressBound))
        {
            if (addressBound && string.IsNullOrWhiteSpace(addressKey))
                return null;

            if (!string.IsNullOrWhiteSpace(addressKey)
                && resolution.Navigation.TryGetParameter(addressKey.Trim(), out var queryTab)
                && !string.IsNullOrEmpty(queryTab)
                && tabKeys.Contains(queryTab))
            {
                return queryTab;
            }
        }

        _ = TryReadStringProperty(view, node.ComponentId, TabsComponent.SelectedKeyProperty, values, out var selected, out var selectedBound);

        if (selectedBound && selected is null)
            return null;

        return selected is not null && tabKeys.Contains(selected) ? selected : tabKeys[0];
    }

    private static bool TryReadStringProperty(CompiledView view, UIComponentId componentId, UIProperty property, IWebRenderValues? values, out string? result, out bool isBound)
    {
        if (!view.State.TryGetValue(componentId, property, out CompiledUIPropertyValue? compiled))
        {
            result = null;
            isBound = false;
            return false;
        }

        isBound = compiled.IsBind;

        if (!compiled.IsBind)
        {
            result = compiled.Value as string;
            return true;
        }

        if (values is not null && values.TryGetValue(new UIPropertyAddress(componentId, property), out var raw))
        {
            result = raw as string;
            return true;
        }

        result = null;
        return true;
    }
}
