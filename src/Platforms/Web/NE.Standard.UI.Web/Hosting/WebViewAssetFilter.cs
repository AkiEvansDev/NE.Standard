using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Web.Abstractions.Assets;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;

namespace NE.Standard.UI.Web.Hosting;

/// <summary>
/// Splits a view's required assets into eager first-paint assets and deferred add-on bundles whose component types appear only
/// inside inert deferred templates (dialogs, closed flyouts, and inactive tab pages).
/// </summary>
internal static class WebViewAssetFilter
{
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
        var deferAlwaysDrawers = view.Options.SideDrawers == UISideDrawers.Always;
        var bottomBar = deferAlwaysDrawers && WebViewRenderer.HasBottomBar(view);
        List<UIComponentId> regionRoots = [with(view.Regions.Length)];

        for (var i = 0; i < view.Regions.Length; i++)
        {
            CompiledRegion region = view.Regions[i];

            if (deferAlwaysDrawers && IsAlwaysDeferredDrawerRegion(region.Key, bottomBar))
                continue;

            regionRoots.Add(region.RootComponentId);
        }

        return WebRenderContext.GatherLiveComponentTypes(resolution, values, [.. regionRoots]);
    }

    private static bool IsAlwaysDeferredDrawerRegion(string regionKey, bool bottomBar)
        => string.Equals(regionKey, RegionNames.RightSide, StringComparison.Ordinal)
            || (!bottomBar && string.Equals(regionKey, RegionNames.LeftSide, StringComparison.Ordinal));
}
