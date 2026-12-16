using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Deliberately does not override <c>HandleRuntimeExceptionAsync</c>: the framework's own behaviour is under test.</summary>
internal sealed partial class UIFailingCommandController() : UIControllerBase
{
    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    [UICommand]
    public void Explode()
        => throw new InvalidOperationException("Server=db-01;Password=hunter2");

    [UICommand]
    [UIAuthorize("admin")]
    public void RestrictedCommand()
        => Title = "Restricted";

    [UICommand]
    public UICommandResult FailWithOwnMessage()
        => UICommandResult.Fail("That name is already taken.");

    [UICommand]
    public void AlreadyRunning()
        => throw new UICommandBusyException("Command 'Export' already has 1 run(s) under way.");
}

internal sealed class UIFailingCommandView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.failing-command";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UIFailingCommandController.Title)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFailingCommandController.Explode)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFailingCommandController.RestrictedCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFailingCommandController.FailWithOwnMessage)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFailingCommandController.AlreadyRunning)));
}

/// <summary>The client never reads <c>success</c>, so a failure carrying no effect is a button that does nothing.</summary>
public sealed class UICommandFailureNotificationTests
{
    /// <summary>An exception message may carry a connection string, so it never reaches the browser unasked.</summary>
    /// <remarks>The framework's word travels as its key, which the page translates as any notification's words.</remarks>
    [Fact]
    public async Task FailedCommandShouldNotifyWithoutLeakingTheExceptionMessage()
    {
        UICommandExecutionResult result = await InvokeAsync(nameof(UIFailingCommandController.Explode));

        Assert.False(result.Command.Success);
        Assert.False(result.Refused);
        Assert.Equal(UIStrings.CommandFailed, Notification(result).Message.Key);
        Assert.True(Notification(result).Message.IsText);
    }

    [Fact]
    public async Task FailedCommandShouldShowTheExceptionMessageWhenDetailIsEnabled()
    {
        UICommandExecutionResult result = await InvokeAsync(
            nameof(UIFailingCommandController.Explode),
            application => _ = application.ConfigureErrorHandling(errors => errors.IncludeExceptionDetail = true)
        );

        Assert.Contains("hunter2", Notification(result).Message.Key, StringComparison.Ordinal);
    }

    /// <summary>A refusal carries its own message: the generic one says too little and the exception's names the command.</summary>
    [Fact]
    public async Task RefusedCommandShouldNotifyWithTheRefusalMessage()
    {
        UICommandExecutionResult result = await InvokeAsync(nameof(UIFailingCommandController.RestrictedCommand));

        Assert.False(result.Command.Success);
        Assert.True(result.Refused);
        Assert.Equal(UIStrings.CommandRefused, Notification(result).Message.Key);
    }

    /// <summary>A run past a command's <c>MaxConcurrent</c> is refused, but told as already running: under PerClient the first run is another tab's.</summary>
    [Fact]
    public async Task BusyCommandShouldNotifyThatItIsAlreadyRunning()
    {
        UICommandExecutionResult result = await InvokeAsync(nameof(UIFailingCommandController.AlreadyRunning));

        Assert.False(result.Command.Success);
        Assert.True(result.Refused);
        Assert.Equal(UIStrings.CommandBusy, Notification(result).Message.Key);
    }

    /// <summary>A message the command wrote is the author's text: it travels as written, read by the plain rule on the page.</summary>
    [Fact]
    public async Task CommandWrittenFailureMessageShouldReachTheUserUnchanged()
    {
        UICommandExecutionResult result = await InvokeAsync(nameof(UIFailingCommandController.FailWithOwnMessage));

        Assert.Equal("That name is already taken.", Notification(result).Message.Key);
        Assert.True(Notification(result).Message.IsText);
    }

    [Fact]
    public async Task NotificationShouldBeSuppressedWhenTurnedOff()
    {
        UICommandExecutionResult result = await InvokeAsync(
            nameof(UIFailingCommandController.Explode),
            application => _ = application.ConfigureErrorHandling(errors => errors.NotifyOnCommandFailure = false)
        );

        Assert.False(result.Command.Success);
        Assert.Empty(result.Command.Effects);
    }

    private static ShowNotificationEffect Notification(UICommandExecutionResult result)
        => Assert.IsType<ShowNotificationEffect>(Assert.Single(result.Command.Effects));

    private static async Task<UICommandExecutionResult> InvokeAsync(string command, Action<UIApplicationBuilder>? configureApplication = null)
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                configureApplication?.Invoke(application);
                _ = application.Route<UIFailingCommandView, UIFailingCommandController>("/failing-command");
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(
            testHost.Host,
            "/failing-command",
            "tab-1",
            credential: "anonymous"
        ).ConfigureAwait(false);

        CompiledUIEvent compiledEvent = resolution.CompiledView.Events.All
            .Single(candidate => string.Equals(candidate.Command, command, StringComparison.Ordinal));

        return await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        ).ConfigureAwait(false);
    }
}
