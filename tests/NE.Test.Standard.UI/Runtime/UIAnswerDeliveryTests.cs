using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// An answer to one caller — a command, a window read — sends that caller its copy of what is queued, through the dispatcher in its turn
/// among the flush's sets; every other attached instance still receives it from the flush, and nobody's queued update is lost to an
/// answer nobody reads.
/// </summary>
public sealed class UIAnswerDeliveryTests
{
    [Fact]
    public async Task ACommandOnOneTabReachesTheOtherTabsOfItsRuntime()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient));

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        IUIRuntime runtime = first.Runtime!;

        Assert.Same(runtime, second.Runtime);

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(first.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)).Id }, TestContext.Current.CancellationToken);

        Assert.True(result.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(first.Handle.Instance.Id), "FromCommand");
        Assert.True(testHost.Updates.SentTo(second.Handle.Instance.Id).IsEmpty);

        ServerChangeSet flushed = await UITestHostFactory.FlushRuntimeAsync(runtime);

        UITestHostFactory.AssertContainsValueUpdate(runtime.ChangesFor(second.Handle.Instance.Id, flushed), "FromCommand");
        Assert.True(runtime.ChangesFor(first.Handle.Instance.Id, flushed).IsEmpty);
    }

    /// <summary>
    /// Two tabs: a push held in its send, a second queued behind it, tab 1's command, then a third push. Tab 1 receives the pushes and its
    /// answer's copy in that order, and the answer goes only once its copy is sent. The second push is not cut by the answer, whose
    /// watermark moves as its copy is sent rather than as it is taken; the third is, so the copy is not sent tab 1 again.
    /// </summary>
    [Fact]
    public async Task AnAnswerGoesInItsTurnAmongThePushesAroundIt()
    {
        GatedSink sink = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient), services => _ = services.AddSingleton<IUIUpdateSink>(sink));

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(first);
        IUIRuntimeConnectionUpdater runtime = (IUIRuntimeConnectionUpdater)first.Runtime!;

        sink.Close();

        controller.Title = "Zero";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        controller.Title = "One";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));

        Task<UICommandExecutionResult> command = testHost.Host.ProcessEventAsync(first.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)).Id }, TestContext.Current.CancellationToken);

        await WaitForQueuedAsync(testHost, 2);

        controller.LastUploadFileName = "Two";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));

        Assert.False(command.IsCompleted);

        sink.Open();

        UICommandExecutionResult result = await command.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Changes.IsEmpty);
        Assert.True(sink.Sent.Count >= 3);

        await sink.WaitForAsync(4);

        Assert.Equal(["Zero", "One", "FromCommand", "Two"], sink.ValuesTo(first.Handle.Instance.Id));
        Assert.Equal(["Zero", "One", "FromCommand Two"], sink.ValuesTo(second.Handle.Instance.Id));
    }

    /// <summary>One tab, whose command takes the queue whole: its answer still waits for the push drained before it.</summary>
    [Fact]
    public async Task AnAnswerOfTheOnlyTabGoesAfterAPushDrainedBeforeIt()
    {
        GatedSink sink = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(configureServices: services => _ = services.AddSingleton<IUIUpdateSink>(sink));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        sink.Close();
        controller.Title = "Pushed";

        Assert.True(await ((IUIRuntimeConnectionUpdater)resolution.Runtime!).FlushToDispatcherAsync(TestContext.Current.CancellationToken));
        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        Task<UICommandExecutionResult> command = testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)).Id }, TestContext.Current.CancellationToken);

        await WaitForQueuedAsync(testHost, 1);

        Assert.False(command.IsCompleted);

        sink.Open();

        Assert.True((await command.WaitAsync(TestContext.Current.CancellationToken)).Changes.IsEmpty);
        Assert.Equal(["Pushed", "FromCommand"], sink.ValuesTo(resolution.Handle.Instance.Id));
    }

    /// <summary>Waits until the host's dispatcher holds <paramref name="count"/> sets behind the one under way.</summary>
    private static async Task WaitForQueuedAsync(UITestHost testHost, int count)
    {
        for (var i = 0; i < 500 && testHost.Host.Dispatcher.PendingCount < count; i++)
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.Equal(count, testHost.Host.Dispatcher.PendingCount);
    }

    [Fact]
    public async Task APostThatChangesAWindowedHostsRuleReachesTheClient()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-1");
        IUIRuntime runtime = resolution.Runtime!;
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        _ = await RequestWindowAsync(testHost, resolution);

        TaskCompletionSource ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

        runtime.Post(_ =>
        {
            controller.MessageFilter = "Message 2";
            return Task.CompletedTask;
        });

        // Posted work runs one at a time in order, so this one runs once the filter's write and its window reload are through.
        runtime.Post(_ =>
        {
            ran.SetResult();
            return Task.CompletedTask;
        });

        await ran.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, controller.Messages.Requests);

        ServerChangeSet flushed = runtime.ChangesFor(resolution.Handle.Instance.Id, await UITestHostFactory.FlushRuntimeAsync(runtime));

        UITestHostFactory.AssertContainsValueUpdate(flushed, "Message 2");
        Assert.Contains(flushed.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Insert);
    }

    [Fact]
    public async Task AWindowReadDoesNotEchoTheReaderItsOwnValue()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-1");

        _ = await RequestWindowAsync(testHost, resolution);

        _ = await testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId("runtime-window-title"), IInputComponent.ValueProperty),
                        Value = "Typed"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        ServerChangeSet window = await RequestWindowAsync(testHost, resolution);

        Assert.DoesNotContain(window.Updates.OfType<ServerValueUIUpdate>(), static update => Equals(update.Value, "Typed"));
    }

    [Fact]
    public async Task ARefusalIsShownOnlyToTheTabThatTypedIt()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient));

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-formatted-input", "tab-1");
        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-formatted-input", "tab-2");

        testHost.Updates.Clear();

        ServerChangeSet answer = await testHost.Host.ProcessChangeSetAsync(
            first.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(first.CompiledView.Graph.GetRequiredComponentId("ship-date"), IInputComponent.ValueProperty),
                        Value = "31.02.2026"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        _ = Assert.Single(answer.Updates.OfType<ServerValidationUIUpdate>());
        Assert.DoesNotContain(testHost.Updates.Changes, static sent => sent.Changes.Updates.OfType<ServerValidationUIUpdate>().Any());

        ServerChangeSet flushed = await UITestHostFactory.FlushRuntimeAsync(first.Runtime!);

        Assert.Empty(flushed.Updates.OfType<ServerValidationUIUpdate>());
    }

    [Fact]
    public async Task ScheduledProcessChangeSetDeliversDependentValuesAndWindowReloadsImmediately()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static persistence => persistence.FlushSchedulerInterval = TimeSpan.FromHours(1)));

        RuntimeResolution scenario = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-sync");
        NE.Standard.UI.Compiled.Models.CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(scenario.CompiledView);

        testHost.Updates.Clear();

        ServerChangeSet syncAnswer = await testHost.Host.ProcessChangeSetAsync(
            scenario.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = input.Address, Value = "ImmediateDependent" }] },
            TestContext.Current.CancellationToken
        );

        Assert.True(syncAnswer.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(scenario.Handle.Instance.Id), "ImmediateDependent");

        RuntimeResolution windowed = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-item-source", "tab-window");

        _ = await RequestWindowAsync(testHost, windowed);
        testHost.Updates.Clear();

        ServerChangeSet windowAnswer = await testHost.Host.ProcessChangeSetAsync(
            windowed.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(windowed.CompiledView.Graph.GetRequiredComponentId("runtime-window-filter"), IInputComponent.ValueProperty),
                        Value = "Message 2"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(windowAnswer.IsEmpty);
        ServerChangeSet delivered = testHost.Updates.SentTo(windowed.Handle.Instance.Id);
        Assert.Contains(delivered.Updates.OfType<ServerCollectionChangeUIUpdate>(), static update => update.Action == CollectionUpdateAction.Insert);
    }

    [Fact]
    public async Task InlineAnswerCancelledMidSendHandsOffInFlightDeliveryAndQueuedPushesInOrder()
    {
        GatedSink sink = new();
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(
            static application => _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient),
            services => _ = services.AddSingleton<IUIUpdateSink>(sink)
        );

        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(first);
        IUIRuntimeConnectionUpdater runtime = (IUIRuntimeConnectionUpdater)first.Runtime!;

        sink.Close();

        using CancellationTokenSource callerCancel = new();
        Task<UICommandExecutionResult> command = testHost.Host.ProcessEventAsync(
            first.Handle,
            new UICommandRequest { EventId = UITestHostFactory.GetEvent(first.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)).Id },
            callerCancel.Token
        );

        await sink.Held.WaitAsync(TestContext.Current.CancellationToken);

        // Queue a subsequent push behind the claimed inline answer drain before cancelling the caller's token.
        controller.LastUploadFileName = "QueuedAfterAnswer";
        Assert.True(await runtime.FlushToDispatcherAsync(TestContext.Current.CancellationToken));

        await callerCancel.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => command);

        sink.Open();
        await sink.WaitForAsync(2);

        // Tab 1 gets its inline answer ("FromCommand"), then the watermark prevents re-echoing "FromCommand" in the follow-up push,
        // while tab 2 receives both "FromCommand" and "QueuedAfterAnswer" from the follow-up push.
        Assert.Equal(["FromCommand", "QueuedAfterAnswer"], sink.ValuesTo(first.Handle.Instance.Id));
        Assert.Equal(["FromCommand QueuedAfterAnswer"], sink.ValuesTo(second.Handle.Instance.Id));
    }

    /// <summary>Records sends in order, with the instances each names; while closed, a send waits until the test opens it.</summary>
    internal sealed class GatedSink : IUIUpdateSink
    {
        private readonly Lock _sync = new();
        private readonly List<(IReadOnlyCollection<string> InstanceIds, ServerChangeSet Changes)> _sent = [];
        private readonly List<(int TargetCount, TaskCompletionSource Reached)> _heldWaiters = [];
        private TaskCompletionSource _gate = Opened();
        private TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _heldCount;

        /// <summary>Completes once a send waits at the closed gate.</summary>
        public Task Held
        {
            get
            {
                lock (_sync)
                    return _held.Task;
            }
        }

        /// <summary>Completes once at least <paramref name="count"/> sends wait at the closed gate.</summary>
        public Task WaitForHeldAsync(int count, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

            Task waiterTask;

            lock (_sync)
            {
                if (_heldCount >= count)
                    return Task.CompletedTask;

                TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _heldWaiters.Add((count, reached));
                waiterTask = reached.Task;
            }

            return waiterTask.WaitAsync(cancellationToken);
        }

        public IReadOnlyList<(IReadOnlyCollection<string> InstanceIds, ServerChangeSet Changes)> Sent
        {
            get
            {
                lock (_sync)
                    return [.. _sent];
            }
        }

        /// <summary>Holds every send from now on, forgetting what was sent before.</summary>
        public void Close()
        {
            lock (_sync)
            {
                _sent.Clear();
                _heldCount = 0;
                _heldWaiters.Clear();
                _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        public void Open()
        {
            lock (_sync)
                _ = _gate.TrySetResult();
        }

        public async Task WaitForAsync(int count)
        {
            for (var i = 0; i < 500 && Sent.Count < count; i++)
                await Task.Delay(10).ConfigureAwait(false);
        }

        /// <summary>The text values each send carried one instance, a send's distinct ones joined by a space, in the order sent.</summary>
        public string[] ValuesTo(string instanceId)
            => [.. Sent
                .Where(sent => sent.InstanceIds.Contains(instanceId))
                .Select(sent => string.Join(' ', sent.Changes.For(instanceId).Updates.OfType<ServerValueUIUpdate>().Select(static update => update.Value).OfType<string>().Distinct()))];

        public async Task SendChangesAsync(UIHandle handle, IReadOnlyCollection<string> instanceIds, ServerChangeSet changes, CancellationToken cancellationToken = default)
        {
            Task gate;

            lock (_sync)
            {
                gate = _gate.Task;

                if (!gate.IsCompleted)
                {
                    _heldCount++;
                    _ = _held.TrySetResult();

                    for (var i = _heldWaiters.Count - 1; i >= 0; i--)
                    {
                        if (_heldCount >= _heldWaiters[i].TargetCount)
                        {
                            _ = _heldWaiters[i].Reached.TrySetResult();
                            _heldWaiters.RemoveAt(i);
                        }
                    }
                }
            }

            await gate.ConfigureAwait(false);

            lock (_sync)
                _sent.Add(([.. instanceIds], changes));
        }

        public Task SendCommandResultAsync(UIHandle handle, UICommandExecutionResult result, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        private static TaskCompletionSource Opened()
        {
            TaskCompletionSource opened = new(TaskCreationOptions.RunContinuationsAsynchronously);

            opened.SetResult();

            return opened;
        }
    }

    private static Task<ServerChangeSet> RequestWindowAsync(UITestHost testHost, RuntimeResolution resolution)
        => testHost.Host.RequestItemWindowAsync(resolution.Handle, new UIItemWindowClientRequest { ComponentId = resolution.CompiledView.Graph.GetRequiredComponentId("runtime-windowed-items"), Anchor = UIItemAnchor.Start, Count = 5 }, TestContext.Current.CancellationToken);
}
