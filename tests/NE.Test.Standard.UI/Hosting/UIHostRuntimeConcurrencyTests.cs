using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Drives the runtime's contended paths deliberately, since its locking rests on the <c>*NoLock</c> convention alone.</summary>
public sealed class UIHostRuntimeConcurrencyTests
{
    [Fact]
    public async Task ConcurrentFlushesShouldDeliverAPendingUpdateExactlyOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Title = "concurrent-drain";

        ServerChangeSet[] results = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken))
        );

        var deliveries = results
            .SelectMany(static changes => changes.Updates.OfType<ServerValueUIUpdate>())
            .Count(static update => Equals(update.Value, "concurrent-drain"));

        // Title is bound twice in the scenario view, so the whole drain carries two updates for it.
        Assert.Equal(2, deliveries);
    }

    /// <summary>Exclusive commands are serialized by the runtime's command lock, so N dispatches must apply N times.</summary>
    [Fact]
    public async Task ConcurrentExclusiveCommandsShouldEachApplyExactlyOnce()
    {
        const int Dispatches = 16;

        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.BumpTitle)
        );

        UICommandExecutionResult[] results = await Task.WhenAll(
            Enumerable.Range(0, Dispatches).Select(_ => testHost.Host.ProcessEventAsync(
                resolution.Handle,
                new UICommandRequest { EventId = compiledEvent.Id },
                TestContext.Current.CancellationToken
            ))
        );

        Assert.All(results, static result => Assert.True(result.Command.Success));
        Assert.Equal(Dispatches, controller.BumpCount);
        Assert.Equal($"bump-{Dispatches}", controller.Title);
    }

    /// <summary>
    /// Two background commands share one <c>PerClient</c> runtime and run concurrently (background bypasses the
    /// exclusive command lock): each still reads its own invoking handle from <c>UIContext.Handle</c>, before and
    /// after the other's invocation runs alongside it.
    /// </summary>
    [Fact]
    public async Task ConcurrentBackgroundCommandsFromTwoHandlesShouldEachSeeTheirOwnHandle()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application => _ = application.ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-2");

        Assert.Same(first.Runtime, second.Runtime);
        Assert.NotEqual(first.Handle.Instance.Id, second.Handle.Instance.Id);

        UITestController controller = Assert.IsType<UITestController>(first.Runtime!.Controller);

        CompiledUIEvent firstEvent = UITestHostFactory.GetEvent(first.CompiledView, nameof(UITestController.BackgroundWork));
        CompiledUIEvent secondEvent = UITestHostFactory.GetEvent(first.CompiledView, nameof(UITestController.SecondBackgroundWork));

        Task<UICommandExecutionResult> firstTask = testHost.Host.ProcessEventAsync(
            first.Handle,
            new UICommandRequest { EventId = firstEvent.Id },
            TestContext.Current.CancellationToken
        );

        Task<UICommandExecutionResult> secondTask = testHost.Host.ProcessEventAsync(
            second.Handle,
            new UICommandRequest { EventId = secondEvent.Id },
            TestContext.Current.CancellationToken
        );

        await Task.WhenAll(controller.BackgroundStarted, controller.SecondBackgroundStarted);

        // Both commands are in flight together: each captured its own handle before waiting on the other.
        Assert.Equal(first.Handle.Instance.Id, controller.FirstBackgroundHandleIdBefore);
        Assert.Equal(second.Handle.Instance.Id, controller.SecondBackgroundHandleIdBefore);

        controller.ReleaseBackground();
        controller.ReleaseSecondBackground();

        _ = await Task.WhenAll(firstTask, secondTask);

        Assert.Equal(first.Handle.Instance.Id, controller.FirstBackgroundHandleIdAfter);
        Assert.Equal(second.Handle.Instance.Id, controller.SecondBackgroundHandleIdAfter);
    }

    /// <summary>
    /// A scheduled flush may drain a command's updates before its result is built, so the change must reach
    /// either the result or <see cref="NE.Standard.UI.Shell.Updates.IUIUpdateSink"/>.
    /// </summary>
    [Fact]
    public async Task ScheduledFlushRacingACommandShouldNotLoseTheChange()
    {
        const int Dispatches = 12;

        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UIHostRuntimeScenarioController()),
            configureApplication: static application =>
            {
                _ = application.Route<UIHostRuntimeScenarioView, UIHostRuntimeScenarioController>("/runtime-scenario");

                // The scheduler is enabled here, unlike everywhere else: it is what races the command.
                _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromMilliseconds(10));
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.BumpTitle)
        );

        for (var i = 1; i <= Dispatches; i++)
        {
            UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
                resolution.Handle,
                new UICommandRequest { EventId = compiledEvent.Id },
                TestContext.Current.CancellationToken
            );

            Assert.True(result.Command.Success);

            var expected = $"bump-{i}";

            // Polled rather than awaited: which of the two channels carries the change is the race itself.
            for (var attempt = 0; attempt < 50 && !WasDelivered(testHost, result, expected); attempt++)
                await Task.Delay(10, TestContext.Current.CancellationToken);

            Assert.True(
                WasDelivered(testHost, result, expected),
                $"'{expected}' reached neither the command result nor the update sink."
            );
        }
    }

    private static bool WasDelivered(UITestHost testHost, UICommandExecutionResult result, string expected)
        => ContainsValue(result.Changes, expected)
        || testHost.Updates.Changes.Any(entry => ContainsValue(entry.Changes, expected));

    private static bool ContainsValue(ServerChangeSet changes, string expected)
        => changes.Updates.OfType<ServerValueUIUpdate>().Any(update => Equals(update.Value, expected));
}
