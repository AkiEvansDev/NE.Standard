using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// What a page reports of itself — on screen or not, its notification permission — counted by its runtime and heard by its controller.
/// </summary>
public sealed class UIClientStateTests
{
    private static readonly UIClientState Hidden = new(IsVisible: false, UINotificationPermission.Default);
    private static readonly UIClientState Shown = new(IsVisible: true, UINotificationPermission.Default);

    /// <summary>A runtime is on screen while any page of it is, counting what each page attached with and reported since.</summary>
    [Fact]
    public async Task ARuntimeIsVisibleWhileAnyOfItsPagesIsOnScreen()
    {
        using UITestHost testHost = CreateHost();
        UIViewResolution view = await ResolveAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, view, "tab-1", Hidden);
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(first.Runtime!.Controller);

        Assert.True(controller.HasViewers);
        Assert.False(controller.HasVisibleViewers);

        RuntimeResolution second = await AttachAsync(testHost, view, "tab-2", Shown);

        Assert.Same(first.Runtime, second.Runtime);
        Assert.True(controller.HasVisibleViewers);

        testHost.Host.ReportClientState(second.Handle, Hidden);

        Assert.False(controller.HasVisibleViewers);

        testHost.Host.ReportClientState(first.Handle, Shown);

        Assert.True(controller.HasVisibleViewers);
        Assert.True(testHost.Host.DetachRuntime(second.Handle));
        Assert.True(controller.HasVisibleViewers);
        Assert.True(testHost.Host.DetachRuntime(first.Handle));
        Assert.False(controller.HasVisibleViewers);
    }

    /// <summary>
    /// A changed permission reaches the controller once, with the page that reported it as its handle; a report that changes only
    /// whether the page is on screen, or nothing, is no change.
    /// </summary>
    [Fact]
    public async Task AChangedPermissionReachesTheControllerOnceWithItsPage()
    {
        using UITestHost testHost = CreateHost();
        UIViewResolution view = await ResolveAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, view, "tab-1", Shown);
        RuntimeResolution second = await AttachAsync(testHost, view, "tab-2", Shown);
        UIRuntime runtime = Assert.IsAssignableFrom<UIRuntime>(first.Runtime);
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(runtime.Controller);

        testHost.Host.ReportClientState(second.Handle, Hidden);
        testHost.Host.ReportClientState(second.Handle, Shown with { NotificationPermission = UINotificationPermission.Granted });
        testHost.Host.ReportClientState(second.Handle, Shown with { NotificationPermission = UINotificationPermission.Granted });
        await runtime.WhenPostedRanAsync();

        (UINotificationPermission previous, UINotificationPermission now, var instanceId) = Assert.Single(controller.PermissionChanges);

        Assert.Equal(UINotificationPermission.Default, previous);
        Assert.Equal(UINotificationPermission.Granted, now);
        Assert.Equal(second.Handle.Instance.Id, instanceId);
        Assert.Equal(UINotificationPermission.Default, first.Handle.ClientState.NotificationPermission);
    }

    /// <summary>
    /// The controller hears its runtime go on and off screen once per flip — the first page attaching on screen, the last one
    /// leaving it — and not while one of its tabs gives way to another.
    /// </summary>
    [Fact]
    public async Task TheControllerHearsItsRuntimeGoOnAndOffScreenOncePerFlip()
    {
        using UITestHost testHost = CreateHost();
        UIViewResolution view = await ResolveAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, view, "tab-1", Shown);
        UIRuntime runtime = Assert.IsAssignableFrom<UIRuntime>(first.Runtime);
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(runtime.Controller);

        Assert.Equal([(false, true)], controller.VisibilityChanges);

        RuntimeResolution second = await AttachAsync(testHost, view, "tab-2", Hidden);

        testHost.Host.ReportClientState(second.Handle, Shown);
        testHost.Host.ReportClientState(first.Handle, Hidden);
        await runtime.WhenPostedRanAsync();

        _ = Assert.Single(controller.VisibilityChanges);

        testHost.Host.ReportClientState(second.Handle, Hidden);
        await runtime.WhenPostedRanAsync();

        Assert.Equal([(false, true), (true, false)], controller.VisibilityChanges);

        testHost.Host.ReportClientState(first.Handle, Shown);
        await runtime.WhenPostedRanAsync();

        Assert.True(testHost.Host.DetachRuntime(first.Handle));
        await runtime.WhenPostedRanAsync();

        Assert.Equal([(false, true), (true, false), (false, true), (true, false)], controller.VisibilityChanges);
    }

    /// <summary>
    /// A connection attaching again (a full resync) brings a handle of its own, read anew: the runtime counts that one, not the one
    /// it replaces, and hears the flip it makes.
    /// </summary>
    [Fact]
    public async Task AConnectionAttachingAgainIsCountedByItsNewState()
    {
        using UITestHost testHost = CreateHost();
        UIViewResolution view = await ResolveAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, view, "tab-1", Shown);
        UIRuntime runtime = Assert.IsAssignableFrom<UIRuntime>(first.Runtime);
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(runtime.Controller);

        // Hidden as the resync went out, its report dropped: the attach carries the state instead.
        RuntimeResolution again = await AttachAsync(testHost, view, "tab-1", Hidden);

        Assert.Same(runtime, again.Runtime);
        Assert.False(controller.HasVisibleViewers);

        // The turn held, as a long command would, so the flip and its flip back both queue behind it on any runner.
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        runtime.Post(_ => release.Task);

        testHost.Host.ReportClientState(again.Handle, Shown);
        testHost.Host.ReportClientState(again.Handle, Hidden);
        release.SetResult();
        await runtime.WhenPostedRanAsync();

        Assert.False(controller.HasVisibleViewers);
        Assert.Equal([(false, true), (true, false)], controller.VisibilityChanges);
    }

    /// <summary>A flip and its flip back that both land before the controller's turn reach it not at all.</summary>
    [Fact]
    public async Task AFlipUndoneBeforeItsTurnIsNotHeard()
    {
        using UITestHost testHost = CreateHost();
        UIViewResolution view = await ResolveAsync(testHost);

        RuntimeResolution first = await AttachAsync(testHost, view, "tab-1", Shown);
        UIRuntime runtime = Assert.IsAssignableFrom<UIRuntime>(first.Runtime);
        UITestLifecycleController controller = Assert.IsType<UITestLifecycleController>(runtime.Controller);

        // Posted work that holds the turn, as a long command would: both reports queue their hook behind it.
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        runtime.Post(_ => release.Task);

        testHost.Host.ReportClientState(first.Handle, Hidden);
        testHost.Host.ReportClientState(first.Handle, Shown);

        release.SetResult();
        await runtime.WhenPostedRanAsync();

        Assert.Equal([(false, true)], controller.VisibilityChanges);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

    private static async Task<UIViewResolution> ResolveAsync(UITestHost testHost)
        => await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/runtime-lifecycle" },
            new UserSessionInitData { ConnectionId = "render", ClientWindowId = "tab-1", Credential = "authenticated" },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost, UIViewResolution view, string windowId, UIClientState state)
        => testHost.Host.AttachRuntimeAsync(view, new UIInstance { Id = windowId + "-connection", WindowId = windowId, Navigation = view.Navigation, ClientState = state }, TestContext.Current.CancellationToken);
}
