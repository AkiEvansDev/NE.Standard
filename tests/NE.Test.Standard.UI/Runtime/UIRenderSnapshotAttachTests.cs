using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// The page a render prepared its runtime for holds that render: its first attach, presenting the render's sequence, is sent only
/// what moved past it, drained meanwhile or still queued. Any other attach is sent the whole page.
/// </summary>
public sealed class UIRenderSnapshotAttachTests
{
    private const string PageId = "page-1";
    private const string ConnectionId = "connection-1";

    [Fact]
    public async Task AnAttachFromAnUnmovedRenderIsSentNothing()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, UIRenderSnapshot render, _) = await RenderAsync(testHost);

        _ = Assert.NotNull(render.Sequence);
        Assert.Contains("render", InsertedKeys(render.Changes));

        ServerChangeSet attach = await AttachAsync(testHost, runtime, render.Sequence);

        Assert.Empty(attach.Updates);
    }

    [Fact]
    public async Task AChangeBetweenTheRenderAndTheAttachIsAllTheAttachCarries()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, UIRenderSnapshot render, UIHostRuntimeScenarioController controller) = await RenderAsync(testHost);

        controller.Items.Add(new UITestItem("drained", "Drained"));

        // Sent to nobody: the render let go of the runtime and the page has not attached yet.
        _ = await UITestHostFactory.FlushRuntimeAsync(runtime);

        controller.Items.Add(new UITestItem("queued", "Queued"));

        ServerChangeSet attach = await AttachAsync(testHost, runtime, render.Sequence);

        Assert.DoesNotContain(attach.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Reset);
        Assert.Equal(["drained", "queued"], InsertedKeys(attach));

        // The runtime still holds "queued" for its flush, which must not send it to the page again.
        ServerChangeSet flushed = await UITestHostFactory.FlushRuntimeAsync(runtime);

        Assert.Equal(["queued"], InsertedKeys(flushed));
        Assert.Empty(InsertedKeys(runtime.ChangesFor(ConnectionId, flushed)));
    }

    [Fact]
    public async Task AListRefilledAnAddAtATimeBeforeTheAttachArrivesAsOneRefill()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, UIRenderSnapshot render, UIHostRuntimeScenarioController controller) = await RenderAsync(testHost);

        controller.Items.Clear();

        foreach (var key in new[] { "a", "b", "c", "d" })
            controller.Items.Add(new UITestItem(key, key));

        ServerChangeSet attach = await AttachAsync(testHost, runtime, render.Sequence);
        ServerCollectionChangeUIUpdate[] collections = [.. attach.Updates.OfType<ServerCollectionChangeUIUpdate>()];

        // The reset and one insert holding every row, read by the page as one refill (#180).
        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], collections.Select(static update => update.Action));
        Assert.Equal(["a", "b", "c", "d"], InsertedKeys(attach));
    }

    [Fact]
    public async Task OnlyTheFirstAttachPresentingTheRendersSequenceStartsFromIt()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, UIRenderSnapshot render, _) = await RenderAsync(testHost);

        ServerChangeSet wrong = await AttachAsync(testHost, runtime, render.Sequence - 1);
        ServerChangeSet again = await runtime.BuildAttachChangesAsync(ConnectionId, [], render.Sequence, TestContext.Current.CancellationToken);

        // A sequence that is not the render's is the whole page, and the render is answered once: a reconnect takes the whole page too.
        Assert.Contains("render", InsertedKeys(wrong));
        Assert.Contains("render", InsertedKeys(again));
    }

    [Fact]
    public async Task AnAttachPresentingNoSequenceIsSentTheWholePage()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, _, _) = await RenderAsync(testHost);

        ServerChangeSet attach = await AttachAsync(testHost, runtime, since: null);

        Assert.Contains(attach.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Reset);
        Assert.Contains("render", InsertedKeys(attach));
    }

    [Fact]
    public async Task AFullResyncBetweenTheRenderAndTheAttachSendsTheWholePage()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        (IUIRuntime runtime, UIRenderSnapshot render, _) = await RenderAsync(testHost);

        runtime.RequestFullResync();
        _ = await UITestHostFactory.FlushRuntimeAsync(runtime);

        ServerChangeSet attach = await AttachAsync(testHost, runtime, render.Sequence);

        Assert.Contains("render", InsertedKeys(attach));
    }

    [Fact]
    public async Task ConcurrentRendersOfASharedRuntimeEachAttachFromTheirOwnSequence()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient));

        UIViewResolution view = await ResolveAsync(testHost).ConfigureAwait(true);
        RuntimeResolution primary = await testHost.Host.AttachRuntimeAsync(view, new UIInstance { Id = "conn-0", WindowId = "tab-0", Navigation = view.Navigation, StartsFromSnapshot = true }, TestContext.Current.CancellationToken).ConfigureAwait(true);
        IUIRuntime runtime = primary.Runtime!;
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(primary);

        controller.Items.Add(new UITestItem("initial", "Initial"));
        _ = await runtime.BuildAttachChangesAsync("conn-0", [], since: null, TestContext.Current.CancellationToken);

        UIRenderSnapshot firstRender = await runtime.BuildRenderSnapshotAsync("page-a", [], TestContext.Current.CancellationToken);

        controller.Items.Add(new UITestItem("between", "Between"));
        _ = await UITestHostFactory.FlushRuntimeAsync(runtime);

        UIRenderSnapshot secondRender = await runtime.BuildRenderSnapshotAsync("page-b", [], TestContext.Current.CancellationToken);

        RuntimeResolution secondAttach = await testHost.Host.AttachRuntimeAsync(view, new UIInstance { Id = "conn-b", WindowId = "tab-b", Navigation = view.Navigation, PageId = "page-b", StartsFromSnapshot = true }, TestContext.Current.CancellationToken).ConfigureAwait(true);
        ServerChangeSet secondChanges = await secondAttach.Runtime!.BuildAttachChangesAsync("conn-b", [], secondRender.Sequence, TestContext.Current.CancellationToken);

        RuntimeResolution firstAttach = await testHost.Host.AttachRuntimeAsync(view, new UIInstance { Id = "conn-a", WindowId = "tab-a", Navigation = view.Navigation, PageId = "page-a", StartsFromSnapshot = true }, TestContext.Current.CancellationToken).ConfigureAwait(true);
        ServerChangeSet firstChanges = await firstAttach.Runtime!.BuildAttachChangesAsync("conn-a", [], firstRender.Sequence, TestContext.Current.CancellationToken);

        Assert.Empty(secondChanges.Updates);
        Assert.DoesNotContain(firstChanges.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Reset);
        Assert.Equal(["between"], InsertedKeys(firstChanges));
    }

    /// <summary>A page render as the web shell makes one: a runtime prepared under a page id, read, and let go.</summary>
    private static async Task<(IUIRuntime Runtime, UIRenderSnapshot Render, UIHostRuntimeScenarioController Controller)> RenderAsync(UITestHost testHost)
    {
        UIViewResolution view = await ResolveAsync(testHost).ConfigureAwait(true);
        UIInstance instance = new() { Id = PageId, WindowId = PageId, Navigation = view.Navigation, PageId = PageId };
        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, instance, TestContext.Current.CancellationToken).ConfigureAwait(true);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem("render", "Render"));

        UIRenderSnapshot render = await resolution.Runtime!.BuildRenderSnapshotAsync(PageId, [], TestContext.Current.CancellationToken).ConfigureAwait(true);

        _ = testHost.Host.DetachRuntime(resolution.Handle);

        return (resolution.Runtime, render, controller);
    }

    private static async Task<ServerChangeSet> AttachAsync(UITestHost testHost, IUIRuntime prepared, long? since)
    {
        UIViewResolution view = await ResolveAsync(testHost).ConfigureAwait(true);
        UIInstance instance = new() { Id = ConnectionId, WindowId = "tab-1", Navigation = view.Navigation, PageId = PageId, StartsFromSnapshot = true };
        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, instance, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Same(prepared, resolution.Runtime);

        return await resolution.Runtime!.BuildAttachChangesAsync(ConnectionId, [], since, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost)
        => testHost.Host.ResolveViewAsync(new UINavigationRequest { Route = "/runtime-deep-items" }, new UserSessionInitData { ConnectionId = ConnectionId, ClientWindowId = "tab-1", Credential = "authenticated" }, cancellationToken: TestContext.Current.CancellationToken);

    private static string[] InsertedKeys(ServerChangeSet changes)
        => [.. changes.Updates.OfType<ServerCollectionChangeUIUpdate>().Where(static update => update.Action == CollectionUpdateAction.Insert).SelectMany(static update => update.Items).Select(static item => item.Key!)];
}
