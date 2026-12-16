using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Colors;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostStartupTests
{
    [Fact]
    public async Task StartupHostShouldResolveRuntimeRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/runtime"),
            UITestData.AuthenticatedSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/runtime", resolution.Route.Route);
        Assert.Equal(UITestRuntimeView.ViewKey, resolution.Route.ViewKey);
        Assert.Equal(typeof(UITestController), resolution.Route.ControllerType);
        Assert.True(resolution.HasController);
        Assert.NotNull(resolution.View);
        Assert.True(resolution.Session.IsAuthenticated);
    }

    [Fact]
    public async Task StartupHostShouldResolveAnonymousStaticRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/static"),
            UITestData.AnonymousSession(),
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("/static", resolution.Route.Route);
        Assert.Equal(UITestStaticView.ViewKey, resolution.Route.ViewKey);
        Assert.False(resolution.HasController);
        Assert.False(resolution.Session.IsAuthenticated);
    }

    [Fact]
    public async Task StartupHostShouldRejectAnonymousRuntimeRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        _ = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            testHost.Host.ResolveViewAsync(
                UITestData.Navigation("/runtime"),
                UITestData.AnonymousSession(),
                cancellationToken: TestContext.Current.CancellationToken
            ));
    }

    [Fact]
    public async Task StartupHostShouldAttachRuntimeAndInitializeController()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(resolution.Runtime);
        Assert.True(resolution.Runtime.IsInitialized);
        Assert.True(resolution.Runtime.IsStarted);

        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime.Controller);

        Assert.True(controller.Initialized);
        Assert.Equal("tab-1", resolution.Handle.Instance.WindowId);
    }

    [Fact]
    public async Task StartupHostShouldReturnNullRuntimeForStaticRoute()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution view = await testHost.Host.ResolveViewAsync(
            UITestData.Navigation("/static"),
            UITestData.AnonymousSession("tab-1"),
            cancellationToken: TestContext.Current.CancellationToken
        );

        RuntimeResolution resolution = await testHost.Host.AttachRuntimeAsync(view, "tab-1", TestContext.Current.CancellationToken);

        Assert.False(view.HasController);
        Assert.Null(resolution.Runtime);
        Assert.Equal("tab-1", resolution.Handle.Instance.WindowId);
    }

    [Fact]
    public async Task StartupHostShouldReusePerWindowRuntimeForSameRouteSessionAndTab()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: app => _ = app.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);
        Assert.Same(first.Runtime, second.Runtime);
        Assert.Same(first.Runtime.Controller, second.Runtime.Controller);
    }

    [Fact]
    public async Task StartupHostShouldCreateDifferentPerWindowRuntimesForDifferentTabs()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: app => _ = app.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerWindow)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.NotNull(first.Runtime);
        Assert.NotNull(second.Runtime);
        Assert.NotSame(first.Runtime, second.Runtime);
    }

    [Fact]
    public async Task RuntimeShouldSendCommandChangesToTheTabThatRaisedIt()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-twin", "tab-1");

        Assert.NotNull(resolution.Runtime);

        CompiledUIEvent setTitleEvent = resolution.CompiledView.Events.All.Single(e => e.Command == nameof(UITestController.SetTitleFromCommand));

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = setTitleEvent.Id,
                DynamicParameters = [],
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.True(result.Changes.IsEmpty);

        Assert.Contains(testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => update.Value is "FromCommand");
    }

    [Fact]
    public void StartupHostShouldCreateDefaultApplicationTheme()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UITheme theme = testHost.Application.Theme;

        Assert.NotNull(theme);

        Assert.NotNull(theme.Light);
        Assert.NotNull(theme.Dark);
        Assert.NotNull(theme.Typography);
        Assert.NotNull(theme.Shape);

        theme.Validate();
    }

    [Fact]
    public void StartupHostShouldUseConfiguredApplicationTheme()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigureTheme(theme =>
                    _ = theme.ConfigureLightPalette(light => light with { Primary = new ColorVariant(ColorName.NebulaAqua) })
                );
            }
        );

        UITheme theme = testHost.Application.Theme;

        Assert.Equal(new ColorVariant(ColorName.NebulaAqua), theme.Light.Primary);
        Assert.NotEqual(theme.Light.Background, theme.Dark.Background);

        // Overriding one token leaves the rest on the standard light palette, not on UIColorPalette's own initializers.
        Assert.Equal(UIThemeDefaults.LightPalette with { Primary = theme.Light.Primary }, theme.Light);

        theme.Validate();
    }

    /// <summary>A queue bound of zero would drop every change set; refused when the options are validated, with its own name.</summary>
    [Fact]
    public void PersistenceOptionsRefuseAQueueBoundBelowOne()
    {
        UIPersistenceOptions options = new() { MaxQueuedChangeSets = 0 };

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(options.Validate);

        Assert.Equal(nameof(UIPersistenceOptions.MaxQueuedChangeSets), error.ParamName);
    }

    [Fact]
    public void PersistenceOptionsRefuseNoRoomForARendersOwnRuntime()
    {
        UIPersistenceOptions options = new() { MaxUnclaimedRuntimesPerSession = 0 };

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(options.Validate);

        Assert.Equal(nameof(UIPersistenceOptions.MaxUnclaimedRuntimesPerSession), error.ParamName);
    }
}
