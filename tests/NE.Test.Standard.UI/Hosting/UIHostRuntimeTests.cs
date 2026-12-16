using System;
using System.Threading.Tasks;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UIHostRuntimeTests
{
    private sealed class RuntimeScenario : IDisposable
    {
        private RuntimeScenario(UITestHost testHost, RuntimeResolution resolution)
        {
            TestHost = testHost;
            Resolution = resolution;
            Controller = UITestHostFactory.GetScenarioController(resolution);
        }

        public UITestHost TestHost { get; }
        public RuntimeResolution Resolution { get; }

        public UIHost Host => TestHost.Host;
        public UITestUpdateSink Updates => TestHost.Updates;
        public UIHandle Handle => Resolution.Handle;
        public CompiledView CompiledView => Resolution.CompiledView;
        public UIHostRuntimeScenarioController Controller { get; }

        public static async Task<RuntimeScenario> CreateAsync()
        {
            UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

            RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost).ConfigureAwait(false);

            testHost.Updates.Clear();

            return new RuntimeScenario(testHost, resolution);
        }

        public void Dispose()
            => TestHost.Dispose();
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldApplyTwoWayInputUpdateWithoutPublishingToSink()
    {
        using RuntimeScenario scenario = await RuntimeScenario.CreateAsync();

        CompiledUIBinding inputBinding = UITestHostFactory.GetInputValueBinding(scenario.CompiledView);

        ServerChangeSet changes = await scenario.Host.ProcessChangeSetAsync(
            scenario.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = inputBinding.Address,
                        Value = "FromClient"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("FromClient", scenario.Controller.Title);
        Assert.True(changes.IsEmpty);
        Assert.Empty(scenario.Updates.Changes);
        Assert.Empty(scenario.Updates.CommandResults);
    }

    [Fact]
    public async Task FlushAsyncShouldSendControllerChangesToTheAttachedPage()
    {
        using RuntimeScenario scenario = await RuntimeScenario.CreateAsync();

        scenario.Controller.Title = "FromController";

        ServerChangeSet changes = await scenario.Host.FlushAsync(scenario.Handle, TestContext.Current.CancellationToken);

        UITestHostFactory.AssertContainsValueUpdate(changes, "FromController");
        Assert.Equal(scenario.Handle.Instance.Id, Assert.Single(scenario.Updates.Changes).Handle.Instance.Id);
        Assert.Empty(scenario.Updates.CommandResults);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldResolveCurrentItemArgumentAndSendItsTabTheChanges()
    {
        using RuntimeScenario scenario = await RuntimeScenario.CreateAsync();

        scenario.Controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "ItemTitle"
        });

        _ = await scenario.Host.FlushAsync(scenario.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            scenario.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem)
        );

        UICommandExecutionResult result = await scenario.Host.ProcessEventAsync(
            scenario.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["item-1"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("ItemTitle", scenario.Controller.Title);
        Assert.True(result.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(scenario.Updates.SentTo(scenario.Handle.Instance.Id), "ItemTitle");
        Assert.Empty(scenario.Updates.CommandResults);
    }

    [Fact]
    public async Task ProcessEventAsyncShouldHandleCommandExceptionAndSendItsTabTheChanges()
    {
        using RuntimeScenario scenario = await RuntimeScenario.CreateAsync();

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            scenario.CompiledView,
            nameof(UIHostRuntimeScenarioController.ThrowingCommand)
        );

        UICommandExecutionResult result = await scenario.Host.ProcessEventAsync(
            scenario.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Handled runtime error.", result.Command.Error);
        Assert.True(scenario.Controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessExclusiveCommand", scenario.Controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", scenario.Controller.Title);
        Assert.True(result.Changes.IsEmpty);
        UITestHostFactory.AssertContainsValueUpdate(scenario.Updates.SentTo(scenario.Handle.Instance.Id), "RuntimeError");
        Assert.Empty(scenario.Updates.CommandResults);
    }

    [Fact]
    public async Task ProcessChangeSetAsyncShouldNotPublishUpdatesToSink()
    {
        using RuntimeScenario scenario = await RuntimeScenario.CreateAsync();

        CompiledUIBinding inputBinding = UITestHostFactory.GetInputValueBinding(scenario.CompiledView);

        ServerChangeSet changes = await scenario.Host.ProcessChangeSetAsync(
            scenario.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = inputBinding.Address,
                        Value = "FromClient"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("FromClient", scenario.Controller.Title);
        Assert.True(changes.IsEmpty);
        Assert.Empty(scenario.Updates.Changes);
        Assert.Empty(scenario.Updates.CommandResults);
    }

    [Fact]
    public async Task DirtyPushSelectionSchedulesMutatedAndRateLimitedRuntimesWithoutIdlePolling()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(application => _ = application.Route<UIHostRuntimeScenarioView, UIHostRuntimeScenarioController>("/runtime-flush-push", route => route.FlushInterval(TimeSpan.FromMilliseconds(50))));
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-flush-push", "tab-push");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        IUIRuntime runtime = resolution.Runtime!;
        DateTime now = DateTime.UtcNow.AddHours(1);

        // Drain any initial attach signal; subsequent idle passes must find nothing.
        _ = testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now);
        Assert.Empty(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now.AddSeconds(1)));

        // First mutation on an idle runtime flushes immediately on the next tick and stamps LastFlushedAtUtc = now.
        controller.Title = "FirstPush";
        IUIRuntime ready = Assert.Single(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now));
        Assert.Same(runtime, ready);
        _ = await ((NE.Standard.UI.Runtime.IUIRuntimeConnectionUpdater)ready).FlushToDispatcherAsync(TestContext.Current.CancellationToken);

        // Second mutation inside FlushInterval (before now + 50 ms) stays scheduled in the dirty set until the interval elapses.
        controller.Title = "SecondPush";
        Assert.Empty(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now.AddMilliseconds(20)));
        Assert.Same(runtime, Assert.Single(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now.AddMilliseconds(60))));
        _ = await ((NE.Standard.UI.Runtime.IUIRuntimeConnectionUpdater)ready).FlushToDispatcherAsync(TestContext.Current.CancellationToken);
        Assert.Empty(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now.AddSeconds(10)));

        // RequestFullResync also signals the dirty set without polling.
        ready.RequestFullResync();
        Assert.Same(ready, Assert.Single(testHost.Host.RuntimeStore.GetRuntimesReadyToFlush(now.AddSeconds(15))));
    }
}
