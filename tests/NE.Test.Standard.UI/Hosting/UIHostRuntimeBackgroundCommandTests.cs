using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A background command the client gave a request id is answered at once and pushes its result when it ends, so the one
/// connection its tab has stays free for values and other commands meanwhile.
/// </summary>
public sealed class UIHostRuntimeBackgroundCommandTests
{
    [Fact]
    public async Task BackgroundCommandIsAnsweredBeforeItEndsAndPushesItsResult()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));
        CompiledUIEvent bump = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BumpTitle));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 5 }, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);
        Assert.True(accepted.Changes.IsEmpty);
        Assert.True(controller.BackgroundStarted.IsCompleted);
        Assert.True(resolution.Runtime!.HasCommandsInFlight);
        Assert.DoesNotContain(testHost.Updates.CommandResults, entry => entry.Result.RequestId is not null);

        // While it runs, the same tab's value lands and a second command runs to its end.
        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, InputChange(resolution, "typed"), TestContext.Current.CancellationToken);

        Assert.Equal("typed", controller.Title);

        UICommandExecutionResult bumped = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = bump.Id }, TestContext.Current.CancellationToken);

        Assert.True(bumped.Command.Success);
        Assert.False(bumped.Accepted);
        Assert.Equal(1, controller.BumpCount);

        testHost.Updates.Clear();
        controller.ReleaseBackground();

        (UIHandle handle, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);

        Assert.Equal(resolution.Handle.Instance.Id, handle.Instance.Id);
        Assert.Equal(5, pushed.RequestId);
        Assert.False(pushed.Accepted);
        Assert.True(pushed.Command.Success);
        Assert.Equal("BackgroundDone", controller.Title);

        // The result does not carry the command's changes: the runtime sends them through the dispatcher ahead of it.
        Assert.True(pushed.Changes.IsEmpty);

        for (var attempt = 0; attempt < 100 && !WasPushed(testHost, "BackgroundDone"); attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.True(WasPushed(testHost, "BackgroundDone"));

        await WaitForNoCommandsAsync(resolution.Runtime);
    }

    [Fact]
    public async Task BackgroundCommandFailingAfterItsAnswerPushesAReportedFailure()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent failure = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundFailure));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = failure.Id, RequestId = 9 }, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);

        (_, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);

        Assert.Equal(9, pushed.RequestId);
        Assert.False(pushed.Command.Success);
        _ = Assert.IsType<ShowNotificationEffect>(Assert.Single(pushed.Command.Effects));
        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("ProcessBackgroundCommand", controller.LastRuntimeExceptionOperation);

        await WaitForNoCommandsAsync(resolution.Runtime!);
    }

    /// <summary>A failure past the command's own result still answers the tab, which would otherwise hold its button until it reconnects.</summary>
    [Fact]
    public async Task BackgroundCommandWhoseExceptionHandlerThrowsStillPushesAFailure()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent failure = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundFailure));

        controller.ThrowFromRuntimeExceptionHandler = true;

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = failure.Id, RequestId = 11 }, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);

        (_, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);

        Assert.Equal(11, pushed.RequestId);
        Assert.False(pushed.Command.Success);
        Assert.True(pushed.Changes.IsEmpty);

        await WaitForNoCommandsAsync(resolution.Runtime!);
    }

    /// <summary>
    /// The run keeps the tab's stay on the runtime, not the invoke's token: the connection closing cancels nothing, and the same window
    /// attached again over a new connection hears its result.
    /// </summary>
    [Fact]
    public async Task BackgroundCommandSurvivesItsConnectionClosingAndReachesThePageAttachedAgain()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        using CancellationTokenSource connection = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 1 }, connection.Token);

        Assert.True(accepted.Accepted);

        await connection.CancelAsync();
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost);

        Assert.Same(resolution.Runtime, again.Runtime);
        Assert.True(resolution.Runtime!.HasCommandsInFlight);

        controller.ReleaseBackground();
        await WaitForNoCommandsAsync(resolution.Runtime);

        Assert.Equal("BackgroundDone", controller.Title);
        (UIHandle handle, UICommandExecutionResult result) = Assert.Single(testHost.Updates.CommandResults, static entry => entry.Result.RequestId == 1);
        Assert.Equal(again.Handle.Instance.Id, handle.Instance.Id);
        Assert.True(result.Changes.IsEmpty);
    }

    /// <summary>The page's retention running out ends its background work, which the runtime would otherwise be kept for.</summary>
    [Fact]
    public async Task BackgroundCommandIsCancelledWhenItsRuntimesRetentionEnds()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        _ = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 2 }, TestContext.Current.CancellationToken);
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        _ = await testHost.Host.RuntimeStore.CleanupAsync(DateTime.UtcNow + TimeSpan.FromDays(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(1));
        await WaitForNoCommandsAsync(resolution.Runtime!);

        Assert.NotEqual("BackgroundDone", controller.Title);
        Assert.Equal(1, await testHost.Host.RuntimeStore.CleanupAsync(DateTime.UtcNow + TimeSpan.FromDays(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(1)));
    }

    /// <summary>
    /// Under PerClient another tab keeps the runtime: a tab away past the retention ends its own background work, as the whole runtime's
    /// retention would, and the runtime stays for the other.
    /// </summary>
    [Fact]
    public async Task BackgroundCommandOfATabAwayPastTheRetentionIsCancelledWhileAnotherTabKeepsTheRuntime()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));

        RuntimeResolution away = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        RuntimeResolution staying = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(away);
        CompiledUIEvent work = UITestHostFactory.GetEvent(away.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        Assert.Same(away.Runtime, staying.Runtime);

        _ = await testHost.Host.ProcessEventAsync(away.Handle, new UICommandRequest { EventId = work.Id, RequestId = 5 }, TestContext.Current.CancellationToken);
        Assert.True(testHost.Host.DetachRuntime(away.Handle));

        // Within the retention the tab may still come back: its work goes on.
        _ = await testHost.Host.RuntimeStore.CleanupAsync(DateTime.UtcNow + TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(1));
        Assert.True(away.Runtime!.HasCommandsInFlight);

        _ = await testHost.Host.RuntimeStore.CleanupAsync(DateTime.UtcNow + TimeSpan.FromDays(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(1));
        await WaitForNoCommandsAsync(away.Runtime);

        Assert.NotEqual("BackgroundDone", controller.Title);
        Assert.False(away.Runtime.IsStopped);
    }

    /// <summary>The tab going to another runtime ends the background work it raised on the one it left.</summary>
    [Fact]
    public async Task BackgroundCommandIsCancelledWhenItsTabGoesToAnotherRuntime()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        _ = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 3 }, TestContext.Current.CancellationToken);
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        RuntimeResolution other = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-formatted-input", "tab-1");

        Assert.NotSame(resolution.Runtime, other.Runtime);
        await WaitForNoCommandsAsync(resolution.Runtime!);
        Assert.NotEqual("BackgroundDone", controller.Title);
        Assert.DoesNotContain(testHost.Updates.CommandResults, static entry => entry.Result.RequestId == 3);
    }

    /// <summary>
    /// A tab that left the runtime while its command ran hears nothing of it: its connection may hold another runtime of the route
    /// now, whose page the result would write over.
    /// </summary>
    [Fact]
    public async Task BackgroundCommandOfATabThatLeftItsRuntimeIsNotPushed()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 3 }, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        controller.ReleaseBackground();
        await WaitForNoCommandsAsync(resolution.Runtime!);

        Assert.Equal("BackgroundDone", controller.Title);
        Assert.DoesNotContain(testHost.Updates.CommandResults, entry => entry.Result.RequestId is not null);
    }

    /// <summary>Without a request id nothing could tell its pushed result apart, so the command is awaited as before.</summary>
    [Fact]
    public async Task BackgroundCommandWithoutARequestIdIsAwaited()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        Task<UICommandExecutionResult> command = testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id }, TestContext.Current.CancellationToken);

        await controller.BackgroundStarted.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(command.IsCompleted);

        controller.ReleaseBackground();
        UICommandExecutionResult result = await command.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Accepted);
        Assert.Null(result.RequestId);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "BackgroundDone");
        Assert.Empty(testHost.Updates.CommandResults);
    }

    /// <summary>
    /// One run of a background command at a time per runtime unless it allows more: a second press — another tab's, or a hand-made
    /// call — is refused as an unauthorised command is, and the command runs again once the first run let go.
    /// </summary>
    [Fact]
    public async Task BackgroundCommandRunsOnceAtATimePerRuntime()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        UICommandExecutionResult first = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 1 }, TestContext.Current.CancellationToken);
        UICommandExecutionResult second = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 2 }, TestContext.Current.CancellationToken);

        Assert.True(first.Accepted);
        Assert.False(second.Accepted);
        Assert.False(second.Command.Success);
        _ = Assert.IsType<UICommandBusyException>(controller.LastRuntimeException);
        Assert.Equal("EnterRun", controller.LastRuntimeExceptionOperation);

        // Awaited without a request id, it is held to the same count.
        UICommandExecutionResult awaited = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id }, TestContext.Current.CancellationToken);

        Assert.False(awaited.Command.Success);

        controller.ReleaseBackground();

        (_, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, pushed.RequestId);
        await WaitForNoCommandsAsync(resolution.Runtime!);

        UICommandExecutionResult again = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 3 }, TestContext.Current.CancellationToken);

        Assert.True(again.Accepted);
        await WaitForNoCommandsAsync(resolution.Runtime!);
    }

    [Fact]
    public void ACommandAllowingNoRunIsRefusedWhenItsControllerIsRead()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIControllerBase.DeclaresCommand(typeof(NoRunController), nameof(NoRunController.Never)));

        Assert.Contains("at least one", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReattachedWindowReceivesDetachedCommandsStateUpdatesAheadOfItsPushedEffects()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();
        using CancellationTokenSource connection = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);
        CompiledUIEvent work = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.BackgroundWork));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = work.Id, RequestId = 1 }, connection.Token);

        Assert.True(accepted.Accepted);

        await connection.CancelAsync();
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost);
        Assert.Same(resolution.Runtime, again.Runtime);

        testHost.Updates.Clear();
        controller.ReleaseBackground();
        await WaitForNoCommandsAsync(resolution.Runtime!);

        System.Collections.Generic.IReadOnlyList<object> sent = testHost.Updates.Sequence;
        var updated = -1;
        var finished = -1;

        for (var i = 0; i < sent.Count; i++)
        {
            if (updated < 0 && sent[i] is ServerChangeSet changes && changes.Updates.OfType<ServerValueUIUpdate>().Any(static update => Equals(update.Value, "BackgroundDone")))
                updated = i;

            if (finished < 0 && sent[i] is UICommandExecutionResult { RequestId: 1 })
                finished = i;
        }

        Assert.True(updated >= 0, "The reattached page never received the state mutation.");
        Assert.True(finished > updated, $"The command result went out at {finished}, ahead of its state mutation at {updated}.");
    }

    [Fact]
    public async Task PageStayRequestedAfterEndPageStaysOrAfterWindowDetachedHonorsEndAndExpiry()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));

        RuntimeResolution away = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");
        _ = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-2");
        UIRuntime runtime = Assert.IsType<UIRuntime>(away.Runtime);

        Assert.True(testHost.Host.DetachRuntime(away.Handle));

        // Created after the socket detached: immediately recorded as left so TakeLeftPageStays expires it.
        CancellationToken lateStay = runtime.PageStay(away.Handle.Instance.WindowId);
        Assert.False(lateStay.IsCancellationRequested);

        CancellationTokenSource[]? expired = runtime.TakeLeftPageStays(DateTime.UtcNow + TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(10));
        Assert.NotNull(expired);
        UIRuntime.CancelStays(expired);
        Assert.True(lateStay.IsCancellationRequested);

        // Once EndPageStays runs, any racing PageStay call returns an already-cancelled token.
        runtime.EndPageStays();
        Assert.True(runtime.PageStay("tab-2").IsCancellationRequested);
    }

    private static ClientChangeSet InputChange(RuntimeResolution resolution, string value)
    {
        CompiledUIBinding input = Assert.Single(
            resolution.CompiledView.Bindings.All,
            binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && binding.Address.Property == IInputComponent.ValueProperty && binding.Mode == UIBindingMode.TwoWay
        );

        return new ClientChangeSet
        {
            Updates =
            [
                new ClientValueUIUpdate
                {
                    Address = input.Address,
                    Value = value
                }
            ]
        };
    }

    private static bool WasPushed(UITestHost testHost, string value)
        => testHost.Updates.Changes.Any(entry => entry.Changes.Updates.OfType<ServerValueUIUpdate>().Any(update => Equals(update.Value, value)));

    // The run lets go of the runtime just after its push, so the count is polled rather than read once.
    private static async Task WaitForNoCommandsAsync(IUIRuntime runtime)
    {
        for (var attempt = 0; attempt < 100 && runtime.HasCommandsInFlight; attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.False(runtime.HasCommandsInFlight);
    }

    private sealed class NoRunController : UIControllerBase
    {
        [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background, MaxConcurrent = 0)]
        internal static Task Never(CancellationToken cancellationToken)
            => Task.Delay(1, cancellationToken);
    }
}
