using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using NE.Test.Standard.UI.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Scheduling;

/// <summary>The scheduled flush: one runtime that cannot be flushed now never holds back another's changes.</summary>
public sealed class UIFlushTaskTests
{
    private const string Route = "/flush-task";

    private static readonly TimeSpan Ends = TimeSpan.FromSeconds(5);

    /// <summary>A runtime whose state lock is held long — an outside <c>InvokeAsync</c> awaiting — leaves every other runtime flushing (#108).</summary>
    [Fact]
    public async Task ARuntimeHeldLongDoesNotStopAnothersFlush()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UIPostTurnController()),
            configureApplication: static application =>
            {
                _ = application.Route<UIPostTurnView, UIPostTurnController>(Route);
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromMilliseconds(10));
            }
        );

        RuntimeResolution held = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution other = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");
        UIPostTurnController heldController = Assert.IsType<UIPostTurnController>(held.Runtime!.Controller);
        UIPostTurnController otherController = Assert.IsType<UIPostTurnController>(other.Runtime!.Controller);

        Assert.NotSame(held.Runtime, other.Runtime);

        UIRuntimeKey heldKey = new(held.Handle.Session.SessionId, Route, null, held.Handle.Instance.WindowId);
        Assert.True(testHost.Host.RuntimeStore.TryGetAttachedEntry(heldKey, held.Handle.Instance.Id, out UIRuntimeEntry? heldEntry));
        DateTime before = heldEntry.LastFlushedAtUtc;

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task holding = held.Runtime.InvokeAsync(async cancellationToken =>
        {
            heldController.Title = "Held";

            await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }, TestContext.Current.CancellationToken);

        // A pass picks the held runtime, with its pending title, and waits on its lock.
        await WhenPickedAsync(testHost, heldKey, held.Handle.Instance.Id, before);

        await other.Runtime.InvokeAsync(() => otherController.Title = "Moved", TestContext.Current.CancellationToken);

        Assert.True(await DeliveredAsync(testHost, "Moved"), "The other runtime's change waited for the held one.");

        gate.SetResult();
        await holding.WaitAsync(Ends, TestContext.Current.CancellationToken);

        Assert.True(await DeliveredAsync(testHost, "Held"), "The held runtime's change was not flushed once it was let go.");
    }

    /// <summary>A route's interval shorter than the scheduler's is kept: the scheduled flush ticks as often as the shortest one declared.</summary>
    [Fact]
    public async Task ARouteIntervalShorterThanTheSchedulersSetsTheTick()
    {
        // The scheduler at an hour: only the route's own interval can bring the change out.
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UIPostTurnController()),
            configureApplication: static application =>
            {
                _ = application.Route<UIPostTurnView, UIPostTurnController>(Route, static route => route.FlushInterval(TimeSpan.FromMilliseconds(20)));
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromHours(1));
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(() => controller.Title = "Ticked", TestContext.Current.CancellationToken);

        Assert.True(await DeliveredAsync(testHost, "Ticked"), "The route's 20 ms interval waited for the scheduler's hour.");
    }

    /// <summary>An infinite scheduler interval flushes nothing on its own, a route's short interval neither: the caller flushes.</summary>
    [Fact]
    public async Task AnInfiniteSchedulerIntervalLeavesTheFlushToTheCaller()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UIPostTurnController()),
            configureApplication: static application =>
            {
                _ = application.Route<UIPostTurnView, UIPostTurnController>(Route, static route => route.FlushInterval(TimeSpan.FromMilliseconds(20)));
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = Timeout.InfiniteTimeSpan);
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(() => controller.Title = "Unscheduled", TestContext.Current.CancellationToken);

        // A true absence check: long enough for a scheduled pass to have sent it, were there one.
        await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

        Assert.DoesNotContain(testHost.Updates.Changes, entry => entry.Changes.Updates.OfType<ServerValueUIUpdate>().Any(update => Equals(update.Value, "Unscheduled")));

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.True(await DeliveredAsync(testHost, "Unscheduled"), "The explicit flush sent nothing.");
    }

    [Fact]
    public async Task DirtyWakeFlushesInvokedWorkAheadOfLongSchedulerInterval()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UIPostTurnController()),
            configureApplication: static application =>
            {
                _ = application.Route<UIPostTurnView, UIPostTurnController>(Route);
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromHours(1));
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-wake");
        UIPostTurnController controller = Assert.IsType<UIPostTurnController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(() => controller.Title = "CoalescedWake", TestContext.Current.CancellationToken);

        Assert.True(await DeliveredAsync(testHost, "CoalescedWake"), "The dirty wakeup waited for the one-hour periodic tick.");
    }

    /// <summary>
    /// An explicit flush goes through the runtime's send queue: a set queued behind a send held on a slow page goes before it, and the
    /// flush answers once its own set is sent.
    /// </summary>
    [Fact]
    public async Task AnExplicitFlushGoesBehindASetAlreadyQueued()
    {
        UIAnswerDeliveryTests.GatedSink sink = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => _ = services.AddSingleton<IUIUpdateSink>(sink));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        IUIRuntimeConnectionUpdater runtime = (IUIRuntimeConnectionUpdater)resolution.Runtime!;

        sink.Close();

        controller.Title = "Zero";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        controller.Title = "One";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));

        controller.Title = "Two";
        Task<ServerChangeSet> flush = testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        // Drained and queued behind the held send, which it cannot pass.
        for (var attempt = 0; attempt < 1_000 && resolution.Runtime!.HasPendingWork; attempt++)
            await Task.Delay(5, TestContext.Current.CancellationToken);

        Assert.False(flush.IsCompleted);

        sink.Open();

        UITestHostFactory.AssertContainsValueUpdate(await flush.WaitAsync(Ends, TestContext.Current.CancellationToken), "Two");

        var sent = sink.ValuesTo(resolution.Handle.Instance.Id);

        Assert.Equal("Zero", sent[0]);
        Assert.Equal("Two", sent[^1]);
    }

    /// <summary>Completes once a scheduled pass has picked the runtime: the store marks it flushed as it hands it to the pass.</summary>
    private static async Task WhenPickedAsync(UITestHost testHost, UIRuntimeKey key, string instanceId, DateTime before)
    {
        UIRuntimeEntry? entry;

        for (var attempt = 0; attempt < 1_000 && testHost.Host.RuntimeStore.TryGetAttachedEntry(key, instanceId, out entry) && entry.LastFlushedAtUtc == before; attempt++)
            await Task.Delay(5, TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.True(testHost.Host.RuntimeStore.TryGetAttachedEntry(key, instanceId, out entry));
        Assert.NotEqual(before, entry.LastFlushedAtUtc);
    }

    private static async Task<bool> DeliveredAsync(UITestHost testHost, string expected)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (testHost.Updates.Changes.Any(entry => entry.Changes.Updates.OfType<ServerValueUIUpdate>().Any(update => Equals(update.Value, expected))))
                return true;

            await Task.Delay(20, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return false;
    }
}
