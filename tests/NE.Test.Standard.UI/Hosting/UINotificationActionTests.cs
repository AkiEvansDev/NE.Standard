using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Records the command and arguments each filtered run was handed; a static log suffices since each test builds its own host.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class UITestArgumentsCommandFilterAttribute : Attribute, IUICommandFilter
{
    public static List<string> Seen { get; } = [];

    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        Seen.Add($"{context.Command.Name}({string.Join(",", context.Arguments.Select(argument => $"{argument.Key}={argument.Value}"))})");

        await next().ConfigureAwait(true);
    }
}

internal sealed partial class UINotificationActionController() : UIControllerBase
{
    private readonly TaskCompletionSource _purgeReleased = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _purgeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _holdStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _holdReleased = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes once a run of <see cref="Purge"/> is under way.</summary>
    public Task PurgeStarted => _purgeStarted.Task;

    /// <summary>Completes once <see cref="Hold"/> holds the exclusive turn.</summary>
    public Task HoldStarted => _holdStarted.Task;

    /// <summary>How many runs of <see cref="Restore"/> there were.</summary>
    public int Restores { get; private set; }

    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    [UICommand]
    public UICommandResult Delete()
        => Deleted(nameof(Restore));

    [UICommand]
    public UICommandResult DeleteRestricted()
        => Deleted(nameof(RestoreRestricted));

    [UICommand]
    public UICommandResult DeleteOfferingNothing()
        => Deleted("NoSuchCommand");

    [UICommand]
    public UICommandResult DeleteOfferingTwoArguments()
        => Deleted(nameof(Rename));

    [UICommand]
    public UICommandResult DeleteOfferingPurge()
        => Deleted(nameof(Purge));

    [UICommand]
    public UICommandResult DeleteOfferingPurgeRestricted()
        => Deleted(nameof(PurgeRestricted));

    private static UICommandResult Deleted(string undo)
        => UICommandResult.Ok([new ShowNotificationEffect("Deleted.") { Action = new UINotificationAction("Undo", undo, "m1"), Duration = TimeSpan.FromSeconds(8) }]);

    // On no button: the toast's action is the only way it runs.
    [UICommand]
    [UITestArgumentsCommandFilter]
    public void Restore(string id)
    {
        Restores++;
        Title = $"Restored {id}";
    }

    [UICommand]
    [UIAuthorize("admin")]
    public void RestoreRestricted(string id)
        => Title = $"Restored {id}";

    [UICommand]
    public void Rename(string id, string name)
        => Title = $"{id} {name}";

    /// <summary>Holds its one run until released, so a second run meets its <c>MaxConcurrent</c>.</summary>
    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    public Task Purge(string? id, CancellationToken cancellationToken)
    {
        Title = $"Purging {id}";
        _ = _purgeStarted.TrySetResult();

        return _purgeReleased.Task.WaitAsync(cancellationToken);
    }

    public void ReleasePurge()
        => _purgeReleased.TrySetResult();

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    [UIAuthorize("admin")]
    public void PurgeRestricted(string? id)
        => Title = $"Purging {id}";

    /// <summary>An exclusive command holding the turn until released, so a press behind it waits for the lock.</summary>
    [UICommand]
    public Task Hold(CancellationToken cancellationToken)
    {
        _ = _holdStarted.TrySetResult();

        return _holdReleased.Task.WaitAsync(cancellationToken);
    }

    public void ReleaseHold()
        => _holdReleased.TrySetResult();
}

internal sealed class UINotificationActionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.notification-action";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UINotificationActionController.Title)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.Delete)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.DeleteRestricted)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.DeleteOfferingNothing)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.DeleteOfferingTwoArguments)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.DeleteOfferingPurge)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.DeleteOfferingPurgeRestricted)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.Purge)))
            .AddChild(new ButtonComponent().OnClick(nameof(UINotificationActionController.Hold)));
}

/// <summary>
/// A notification's action is the controller's command run through the ordinary command path, offered to the page as an id it can run
/// once and nothing else.
/// </summary>
public sealed class UINotificationActionTests
{
    [Fact]
    public async Task AnOfferedActionShouldRunItsCommandThroughTheFiltersWithItsArgument()
    {
        UITestArgumentsCommandFilterAttribute.Seen.Clear();

        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Delete)).ConfigureAwait(true));
        UICommandExecutionResult result = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        Assert.True(result.Command.Success);
        Assert.Equal(["Restore(id=m1)"], UITestArgumentsCommandFilterAttribute.Seen);
        Assert.Equal("Restored m1", Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller).Title);
    }

    [Fact]
    public async Task AnOfferedActionShouldTravelAsItsWordsAndIdOnly()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        ShowNotificationEffect notification = Assert.IsType<ShowNotificationEffect>(Assert.Single((await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Delete)).ConfigureAwait(true)).Command.Effects));

        Assert.Equal(TimeSpan.FromSeconds(8), notification.Duration);
        Assert.Equal(32, notification.Action!.Id!.Length);
        Assert.Equal(UIPhrase.Text("Undo"), notification.Action.Title);
    }

    [Fact]
    public async Task AnOfferedActionShouldRunOnceOnly()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Delete)).ConfigureAwait(true));

        Assert.True((await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true)).Command.Success);

        UICommandExecutionResult again = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        // Not refused: nothing is left on offer for the button to press again.
        Assert.False(again.Command.Success);
        Assert.False(again.Refused);
        Assert.Equal(UIStrings.CommandRefused, Notification(again).Message.Key);
    }

    /// <summary>An id the runtime never offered is refused as an unauthorised command is: it is all that stands between a page and a run.</summary>
    [Fact]
    public async Task AnActionNeverOfferedShouldBeRefused()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UICommandExecutionResult result = await RunAsync(testHost.Host, resolution, "0123456789abcdef0123456789abcdef").ConfigureAwait(true);

        Assert.False(result.Command.Success);
        Assert.Equal(UIStrings.CommandRefused, Notification(result).Message.Key);
        Assert.Equal("Initial", Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller).Title);
    }

    [Fact]
    public async Task AnOfferedActionShouldBeAuthorizedAsAPressIs()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.DeleteRestricted)).ConfigureAwait(true));
        UICommandExecutionResult result = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        Assert.False(result.Command.Success);
        Assert.Equal(UIStrings.CommandRefused, Notification(result).Message.Key);
        Assert.Equal("Initial", Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller).Title);
    }

    /// <summary>The run's filters refuse it after it took the offer: the offer is spent, so the answer is not a refusal to press again.</summary>
    [Fact]
    public async Task AnOfferedActionItsFiltersRefuseShouldSpendTheOffer()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.DeleteRestricted)).ConfigureAwait(true));
        UICommandExecutionResult result = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);
        UICommandExecutionResult again = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        Assert.False(result.Refused);
        Assert.False(again.Command.Success);
        Assert.False(again.Refused);
    }

    /// <summary>A detached run's pushed result says what an awaited one's answer says: the filters' refusal spent the offer.</summary>
    [Fact]
    public async Task ADetachedOfferedActionItsFiltersRefuseShouldPushTheSameAnswer()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.DeleteOfferingPurgeRestricted)).ConfigureAwait(true));
        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { Action = action.Id, RequestId = 7 }, TestContext.Current.CancellationToken).ConfigureAwait(true);

        (_, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(accepted.Accepted);
        Assert.Equal(7, pushed.RequestId);
        Assert.False(pushed.Command.Success);
        Assert.False(pushed.Refused);
    }

    /// <summary>A background command's <c>MaxConcurrent</c> counts a run an action starts as it counts a press's.</summary>
    [Fact]
    public async Task AnOfferedActionShouldBeHeldToItsCommandsRuns()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);
        UINotificationActionController controller = Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.DeleteOfferingPurge)).ConfigureAwait(true));
        CompiledUIEvent purge = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UINotificationActionController.Purge));
        UICommandExecutionResult pressed = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = purge.Id, RequestId = 1 }, TestContext.Current.CancellationToken).ConfigureAwait(true);
        UICommandExecutionResult run = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { Action = action.Id, RequestId = 2 }, TestContext.Current.CancellationToken).ConfigureAwait(true);

        controller.ReleasePurge();

        Assert.True(pressed.Accepted);
        Assert.False(run.Command.Success);
        Assert.Equal(UIStrings.CommandBusy, Notification(run).Message.Key);
    }

    /// <summary>A press refused as busy is not a run: the offer stands, and the next press within the undo window runs it.</summary>
    [Fact]
    public async Task AnOfferedActionRefusedAsBusyShouldRunOnTheNextPress()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);
        UINotificationActionController controller = Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.DeleteOfferingPurge)).ConfigureAwait(true));
        Task<UICommandExecutionResult> pressed = PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Purge));

        await controller.PurgeStarted.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        UICommandExecutionResult busy = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        controller.ReleasePurge();
        _ = await pressed.ConfigureAwait(true);

        UICommandExecutionResult again = await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true);

        Assert.Equal(UIStrings.CommandBusy, Notification(busy).Message.Key);
        Assert.True(busy.Refused);
        Assert.True(again.Command.Success);
        Assert.False(again.Refused);
        Assert.Equal("Purging m1", controller.Title);
    }

    /// <summary>A press whose wait for the exclusive turn was cancelled ran nothing: the offer stands for the next press.</summary>
    [Fact]
    public async Task AnOfferedActionWhoseWaitWasCancelledShouldRunOnTheNextPress()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);
        UINotificationActionController controller = Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Delete)).ConfigureAwait(true));
        Task<UICommandExecutionResult> holding = PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Hold));

        await controller.HoldStarted.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        using (CancellationTokenSource dropped = new())
        {
            Task<UICommandExecutionResult> waiting = testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { Action = action.Id }, dropped.Token);

            await dropped.CancelAsync().ConfigureAwait(true);
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting).ConfigureAwait(true);
        }

        controller.ReleaseHold();
        _ = await holding.ConfigureAwait(true);

        Assert.True((await RunAsync(testHost.Host, resolution, action.Id!).ConfigureAwait(true)).Command.Success);
        Assert.Equal("Restored m1", controller.Title);
    }

    /// <summary>Two presses of one offer waiting behind the same exclusive turn: one runs it, the other is refused as spent.</summary>
    [Fact]
    public async Task TwoPressesOfAnOfferedActionShouldRunItOnce()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);
        UINotificationActionController controller = Assert.IsType<UINotificationActionController>(resolution.Runtime!.Controller);

        UINotificationAction action = OfferedAction(await PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Delete)).ConfigureAwait(true));
        Task<UICommandExecutionResult> holding = PressAsync(testHost.Host, resolution, nameof(UINotificationActionController.Hold));

        await controller.HoldStarted.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Task<UICommandExecutionResult> first = RunAsync(testHost.Host, resolution, action.Id!);
        Task<UICommandExecutionResult> second = RunAsync(testHost.Host, resolution, action.Id!);

        controller.ReleaseHold();
        _ = await holding.ConfigureAwait(true);

        UICommandExecutionResult[] results = await Task.WhenAll(first, second).ConfigureAwait(true);

        Assert.Equal(1, controller.Restores);
        _ = Assert.Single(results, result => result.Command.Success);
        Assert.Equal(UIStrings.CommandRefused, Notification(Assert.Single(results, result => !result.Command.Success)).Message.Key);
    }

    /// <summary>A command the controller does not declare, or one that takes more than the action hands it, is no button: the words still show.</summary>
    [Theory]
    [InlineData(nameof(UINotificationActionController.DeleteOfferingNothing))]
    [InlineData(nameof(UINotificationActionController.DeleteOfferingTwoArguments))]
    public async Task AnActionThatCannotBeOfferedShouldLeaveTheNotificationWithoutAnId(string command)
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await AttachAsync(testHost).ConfigureAwait(true);

        UICommandExecutionResult result = await PressAsync(testHost.Host, resolution, command).ConfigureAwait(true);
        ShowNotificationEffect notification = Notification(result);

        Assert.True(result.Command.Success);
        Assert.Equal("Deleted.", notification.Message.Key);
        Assert.Null(notification.Action!.Id);
    }

    private static UINotificationAction OfferedAction(UICommandExecutionResult result)
    {
        UINotificationAction action = Assert.IsType<UINotificationAction>(Notification(result).Action);

        Assert.NotNull(action.Id);

        return action;
    }

    private static ShowNotificationEffect Notification(UICommandExecutionResult result)
        => Assert.IsType<ShowNotificationEffect>(Assert.Single(result.Command.Effects));

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: application => _ = application.Route<UINotificationActionView, UINotificationActionController>("/notification-action"));

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/notification-action", "tab-1");

    private static Task<UICommandExecutionResult> PressAsync(UIHost host, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id }, TestContext.Current.CancellationToken);
    }

    private static Task<UICommandExecutionResult> RunAsync(UIHost host, RuntimeResolution resolution, string action)
        => host.ProcessEventAsync(resolution.Handle, new UICommandRequest { Action = action }, TestContext.Current.CancellationToken);
}
