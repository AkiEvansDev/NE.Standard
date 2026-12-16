using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// <c>OnNavigatedAsync</c> runs for the render that builds a runtime and for every attach, before <c>OnAttachedAsync</c>, so a
/// parameter that shapes the first paint is read in one place; the attach of the tab whose render just ran it skips it.
/// </summary>
public sealed class UIControllerNavigatedTests
{
    public const string Route = "/runtime-navigated";

    [Fact]
    public async Task TheRenderThatBuildsTheRuntimeRunsItAndItsOwnAttachDoesNot()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerWindow);

        RuntimeResolution render = await AttachAsync(testHost, "page-1", "page-1", "page-1", "1");
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(render.Runtime!.Controller);

        // What the render paints is read after this.
        Assert.Equal(["initialized", "navigated 1"], controller.Log);
        Assert.Equal("1", controller.Shown);

        Assert.True(testHost.Host.DetachRuntime(render.Handle));

        _ = await AttachAsync(testHost, "connection-1", "tab-1", "page-1", "1");
        _ = await AttachAsync(testHost, "connection-2", "tab-1", pageId: null, "2");

        Assert.Equal(["initialized", "navigated 1", "attached 1", "navigated 2", "attached 2"], controller.Log);
        Assert.Equal("2", controller.Shown);
    }

    /// <summary>A render that finds the runtime already running may be painting another tab's page, so it leaves the hook to the attach.</summary>
    [Fact]
    public async Task ARenderOfARunningRuntimeLeavesItToTheAttach()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);

        RuntimeResolution first = await AttachAsync(testHost, "connection-1", "tab-1", pageId: null, "1");
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(first.Runtime!.Controller);

        RuntimeResolution render = await AttachAsync(testHost, "page-2", "page-2", "page-2", "2");

        Assert.Same(first.Runtime, render.Runtime);
        Assert.Equal(["initialized", "navigated 1", "attached 1"], controller.Log);

        Assert.True(testHost.Host.DetachRuntime(render.Handle));
        _ = await AttachAsync(testHost, "connection-2", "tab-2", "page-2", "2");

        Assert.Equal(["initialized", "navigated 1", "attached 1", "navigated 2", "attached 2"], controller.Log);
    }

    /// <summary>Another page's navigation between a render and its tab's attach moves the runtime, so that attach runs the hook again.</summary>
    [Fact]
    public async Task ANavigationBetweenARenderAndItsAttachRunsItAgain()
    {
        using UITestHost testHost = CreateHost(UIRuntimeLifetime.PerClient);

        RuntimeResolution render = await AttachAsync(testHost, "page-1", "page-1", "page-1", "1");
        UITestNavigatedController controller = Assert.IsType<UITestNavigatedController>(render.Runtime!.Controller);

        Assert.True(testHost.Host.DetachRuntime(render.Handle));

        _ = await AttachAsync(testHost, "connection-2", "tab-2", pageId: null, "2");
        _ = await AttachAsync(testHost, "connection-1", "tab-1", "page-1", "1");

        Assert.Equal(["initialized", "navigated 1", "navigated 2", "attached 2", "navigated 1", "attached 1"], controller.Log);
        Assert.Equal("1", controller.Shown);
    }

    internal static UITestHost CreateHost(UIRuntimeLifetime lifetime, Action<UIApplicationBuilder>? configure = null, Action<IServiceCollection>? configureServices = null)
        => UITestHostFactory.Create(
            configureServices,
            application =>
            {
                _ = application.ConfigurePersistence(options => options.Lifetime = lifetime);
                _ = application.Route<UITestStaticView, UITestNavigatedController>(Route, static route => route.AllowAnonymous());
                configure?.Invoke(application);
            }
        );

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost, string instanceId, string windowId, string? pageId, string m)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, UITestData.Navigation(Route, ("m", m)), windowId, instanceId, pageId);
}

/// <summary>Records the hooks it hears in order, and what the connection and the session's zone read inside the navigation hook.</summary>
internal sealed class UITestNavigatedController : UIControllerBase
{
    private readonly Lock _sync = new();
    private readonly List<string> _log = [];

    public IReadOnlyList<string> Log
    {
        get
        {
            lock (_sync)
                return [.. _log];
        }
    }

    /// <summary>The parameter the page shows, as the navigation hook set it.</summary>
    public string? Shown { get; private set; }

    /// <summary>The connection the navigation hook last ran for.</summary>
    public UIConnectionInfo? Connection { get; private set; }

    /// <summary>What noon on 15 January 2026, UTC, read on the reader's clock in the navigation hook.</summary>
    public DateTime? NoonOnTheReadersClock { get; private set; }

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        Add("initialized");
        return Task.CompletedTask;
    }

    protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        Shown = navigation.TryGetParameter("m", out var m) ? m : null;
        Connection = Context.Connection;
        NoonOnTheReadersClock = Context.ToLocalTime(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc));

        Add($"navigated {Shown}");
        return Task.CompletedTask;
    }

    protected override Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        Add($"attached {(navigation.TryGetParameter("m", out var m) ? m : null)}");
        return Task.CompletedTask;
    }

    private void Add(string entry)
    {
        lock (_sync)
            _log.Add(entry);
    }
}
