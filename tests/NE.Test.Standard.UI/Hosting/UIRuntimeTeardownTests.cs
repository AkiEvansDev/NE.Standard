using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed class UITestDisposeLog
{
    public List<UITestDisposeProbe> Probes { get; } = [];
}

/// <summary>A scoped service of the page's, which has to go with its runtime.</summary>
internal sealed class UITestDisposeProbe : IDisposable
{
    public UITestDisposeProbe(UITestDisposeLog log)
    {
        log.Probes.Add(this);
    }

    public bool Disposed { get; private set; }

    public void Dispose()
        => Disposed = true;
}

/// <summary>A controller whose own dispose fails, as application code may.</summary>
internal sealed class UITestThrowingDisposeController(UITestDisposeProbe probe) : UIControllerBase
{
    public UITestDisposeProbe Probe { get; } = probe;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        throw new InvalidOperationException("The controller's dispose failed.");
    }
}

/// <summary>How a runtime goes: not under a call still running on it, and not stopping the others when its own dispose throws.</summary>
public sealed class UIRuntimeTeardownTests
{
    /// <summary>A session ended while its page reads a window waits for the read, which finishes against a runtime still whole.</summary>
    [Fact]
    public async Task AWindowReadHoldsTheRuntimeAgainstTheSessionsEnd()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        controller.Messages.BeforeRead = () => release.Task;

        Task<ServerChangeSet> reading = testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("runtime-windowed-items"),
                Anchor = UIItemAnchor.Start,
                Count = 5
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(1, controller.Messages.Requests);

        await testHost.Host.EndSessionAsync(resolution.Handle.Session.SessionId, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(resolution.Runtime.IsStopped);

        release.SetResult();
        _ = await reading.ConfigureAwait(true);

        Assert.Null(controller.LastRuntimeException);
        Assert.Equal(5, controller.Messages.Items.Count);
        Assert.True(resolution.Runtime.IsStopped);
    }

    /// <summary>A session ended while a flush re-reads a window waits for the read, as it waits for a page's own read.</summary>
    [Fact]
    public async Task AFlushsWindowReadHoldsTheRuntimeAgainstTheSessionsEnd()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("runtime-windowed-items"),
                Anchor = UIItemAnchor.Start,
                Count = 5
            },
            TestContext.Current.CancellationToken
        );

        controller.Messages.BeforeRead = () => release.Task;
        controller.MessageFilter = "Message 2";

        Task<ServerChangeSet> flushing = testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Equal(2, controller.Messages.Requests);

        await testHost.Host.EndSessionAsync(resolution.Handle.Session.SessionId, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(resolution.Runtime.IsStopped);

        release.SetResult();
        _ = await flushing.ConfigureAwait(true);

        Assert.Null(controller.LastRuntimeException);
        Assert.True(resolution.Runtime.IsStopped);
    }

    /// <summary>One page's controller failing to dispose leaves the session's other pages sent to sign in and disposed all the same.</summary>
    [Fact]
    public async Task ARuntimeWhoseDisposeThrowsDoesNotStopTheSessionsOtherPagesGoing()
    {
        UITestDisposeLog log = new();

        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddSingleton(log);
                _ = services.AddScoped<UITestDisposeProbe>();
            },
            configureApplication: static application =>
            {
                _ = application.Route<UITestStaticView, UITestThrowingDisposeController>("/throwing-dispose");
                _ = application.SignInView<UITestStaticView>("/sign-in");
            }
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/throwing-dispose", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/throwing-dispose", "tab-2");

        Assert.NotSame(first.Runtime, second.Runtime);

        await testHost.Services.GetRequiredService<IUISessions>().EndSessionAsync(first.Handle.Session.SessionId, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, testHost.Updates.CommandResults.Count);
        Assert.True(first.Runtime!.IsStopped);
        Assert.True(second.Runtime!.IsStopped);
        Assert.Equal(2, log.Probes.Count);
        Assert.All(log.Probes, static probe => Assert.True(probe.Disposed));
    }

    /// <summary>A route with no interval of its own flushes on the scheduler's tick, however short, not on a fixed 50 ms.</summary>
    [Fact]
    public async Task ARoutesDefaultFlushIntervalIsTheSchedulersTick()
    {
        TimeSpan tick = TimeSpan.FromMilliseconds(10);

        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(persistence => persistence.FlushSchedulerInterval = tick);
                _ = application.Route<UITestRuntimeView, UITestController>("/own-interval", static route => route.FlushInterval(TimeSpan.FromSeconds(1)));
            }
        );

        RuntimeResolution byDefault = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution byRoute = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/own-interval", "tab-1");

        Assert.Equal(tick, FlushIntervalOf(testHost, byDefault, "/runtime"));
        Assert.Equal(TimeSpan.FromSeconds(1), FlushIntervalOf(testHost, byRoute, "/own-interval"));
    }

    /// <summary>The scheduled flush ticks at the shortest interval declared, but never under its floor of 10 ms.</summary>
    [Theory]
    [InlineData(1, 10)]
    [InlineData(25, 25)]
    public void TheFlushTickStopsAtItsFloor(int routeMilliseconds, int tickMilliseconds)
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromSeconds(1));
                _ = application.Route<UITestRuntimeView, UITestController>("/own-interval", route => route.FlushInterval(TimeSpan.FromMilliseconds(routeMilliseconds)));
            }
        );

        Assert.Equal(TimeSpan.FromMilliseconds(tickMilliseconds), UIHost.FlushTick(testHost.Application));
    }

    private static TimeSpan FlushIntervalOf(UITestHost testHost, RuntimeResolution resolution, string route)
    {
        UIRuntimeKey key = new(resolution.Handle.Session.SessionId, route, null, resolution.Handle.Instance.WindowId);

        Assert.True(testHost.Host.RuntimeStore.TryGetAttachedEntry(key, resolution.Handle.Instance.Id, out UIRuntimeEntry? entry));

        return entry.Flush.Interval;
    }
}
