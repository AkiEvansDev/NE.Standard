using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Server.Hosting;

/// <summary>
/// Everything a freshly rendered page must be told: every bound value, plus one synthetic insert per bound collection. Applying
/// it twice must be a no-op, since an attach that does not start from the render sends it again.
/// </summary>
internal static class WebInitialChanges
{
    private static readonly ConditionalWeakTable<CompiledView, CachedViewBindings> ViewBindingsCache = [];
    private static readonly ConditionalWeakTable<int[], UIBindingId[]> TypedBindingIdsCache = [];

    private sealed record CachedViewBindings(int[] Ids, UIBindingId[] BindingIds);

    /// <summary>
    /// The page's change set; for the runtime the render prepared (<paramref name="pageId"/>), read in one hold with the sequence it
    /// stands at, which the page's first attach presents.
    /// </summary>
    public static async Task<UIRenderSnapshot> BuildAsync(IUIRuntime? runtime, string? pageId, IReadOnlyList<int> initBindingIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(initBindingIds);

        if (runtime is null)
            return new UIRenderSnapshot { Changes = ServerChangeSet.Empty };

        UIBindingId[] bindingIds = ToBindingIds(initBindingIds);

        if (pageId is not null)
            return await runtime.BuildRenderSnapshotAsync(pageId, bindingIds, cancellationToken).ConfigureAwait(false);

        return new UIRenderSnapshot
        {
            Changes = await runtime.BuildConsistentSnapshotAsync(bindingIds, cancellationToken).ConfigureAwait(false)
        };
    }

    /// <summary>The component property binding ids of <paramref name="view"/>, read once per compiled view.</summary>
    public static int[] FromView(CompiledView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        return ViewBindingsCache.GetValue(view, BuildCachedViewBindings).Ids;
    }

    /// <summary>The init bindings as the runtime takes them, reusing the typed array when handed a cached <c>int[]</c>.</summary>
    public static UIBindingId[] ToBindingIds(IReadOnlyList<int> initBindingIds)
    {
        ArgumentNullException.ThrowIfNull(initBindingIds);

        if (initBindingIds is int[] array)
            return TypedBindingIdsCache.GetValue(array, BuildBindingIds);

        return BuildBindingIds(initBindingIds);
    }

    private static CachedViewBindings BuildCachedViewBindings(CompiledView view)
    {
        List<int> ids = [];

        foreach (CompiledUIBinding binding in view.Bindings.All)
        {
            if (binding.Kind == CompiledUIBindingKind.ComponentProperty)
                ids.Add(binding.Id.Value);
        }

        var rawIds = ids.ToArray();
        UIBindingId[] typedIds = BuildBindingIds(rawIds);

        TypedBindingIdsCache.AddOrUpdate(rawIds, typedIds);

        return new CachedViewBindings(rawIds, typedIds);
    }

    private static UIBindingId[] BuildBindingIds(IReadOnlyList<int> initBindingIds)
    {
        if (initBindingIds.Count == 0)
            return [];

        UIBindingId[] bindingIds = new UIBindingId[initBindingIds.Count];

        for (var i = 0; i < bindingIds.Length; i++)
            bindingIds[i] = new UIBindingId(initBindingIds[i]);

        return bindingIds;
    }
}
