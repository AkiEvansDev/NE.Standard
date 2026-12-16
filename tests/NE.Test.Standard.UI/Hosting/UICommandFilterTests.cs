using System;
using System.Collections.Generic;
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
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Records the order filters ran in; a static log suffices since each test builds its own host.</summary>
internal static class UITestCommandFilterLog
{
    public static List<string> Entries { get; } = [];

    public static void Clear()
        => Entries.Clear();
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class UITestTraceCommandFilterAttribute(string name, int order = 0) : Attribute, IUICommandFilter
{
    public string Name => name;

    public int Order => order;

    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        UITestCommandFilterLog.Entries.Add($"{name}:before");

        await next().ConfigureAwait(false);

        UITestCommandFilterLog.Entries.Add($"{name}:after");
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal sealed class UITestShortCircuitCommandFilterAttribute : Attribute, IUICommandFilter
{
    public Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Result = UICommandResult.Fail("Short-circuited.");

        return Task.CompletedTask;
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal sealed class UITestAddEffectCommandFilterAttribute : Attribute, IUICommandFilter
{
    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        await next().ConfigureAwait(false);

        context.Result = UICommandResult.Ok([new ShowNotificationEffect("Added by a filter.", UIColorStyle.Success)]);
    }
}

[UITestTraceCommandFilter("controller")]
internal sealed partial class UIFilteredCommandController() : UIControllerBase
{
    [RecursiveMember]
    public partial string Title { get; set; } = "Initial";

    [UICommand]
    [UITestTraceCommandFilter("method")]
    public void TracedCommand()
        => UITestCommandFilterLog.Entries.Add("command");

    [UICommand]
    [UITestShortCircuitCommandFilter]
    public void NeverRuns()
        => UITestCommandFilterLog.Entries.Add("command");

    [UICommand]
    [UITestAddEffectCommandFilter]
    public void PlainCommand()
        => Title = "Ran";

    [UICommand]
    [UITestTraceCommandFilter("outer-method", -20)]
    public void OuterFilteredCommand()
        => UITestCommandFilterLog.Entries.Add("command");
}

internal sealed class UIFilteredCommandView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.filtered-command";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UIFilteredCommandController.Title)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFilteredCommandController.TracedCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFilteredCommandController.NeverRuns)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFilteredCommandController.PlainCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIFilteredCommandController.OuterFilteredCommand)));
}

internal sealed class UITestGlobalCommandFilter : IUICommandFilter
{
    public int Order => -10;

    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        UITestCommandFilterLog.Entries.Add("global:before");

        await next().ConfigureAwait(false);

        UITestCommandFilterLog.Entries.Add("global:after");
    }
}

public sealed class UICommandFilterTests
{
    [Fact]
    public async Task FiltersShouldNestAroundTheCommandInOrder()
    {
        UITestCommandFilterLog.Clear();

        _ = await InvokeAsync(
            nameof(UIFilteredCommandController.TracedCommand),
            application => _ = application.AddCommandFilter(new UITestGlobalCommandFilter())
        );

        Assert.Equal(
            ["global:before", "controller:before", "method:before", "command", "method:after", "controller:after", "global:after"],
            UITestCommandFilterLog.Entries
        );
    }

    /// <summary>The order is one chain across the attachments, as a view's is: a method filter below a global filter's order runs outside it.</summary>
    [Fact]
    public async Task FilterOrderShouldCrossTheAttachments()
    {
        UITestCommandFilterLog.Clear();

        _ = await InvokeAsync(
            nameof(UIFilteredCommandController.OuterFilteredCommand),
            application => _ = application.AddCommandFilter(new UITestGlobalCommandFilter())
        );

        Assert.Equal(
            ["outer-method:before", "global:before", "controller:before", "command", "controller:after", "global:after", "outer-method:after"],
            UITestCommandFilterLog.Entries
        );
    }

    /// <summary>Once a command has run, its writes are on their way and no filter can take them back.</summary>
    [Fact]
    public async Task ShortCircuitingFilterShouldPreventTheCommandFromRunning()
    {
        UITestCommandFilterLog.Clear();

        UICommandExecutionResult result = await InvokeAsync(nameof(UIFilteredCommandController.NeverRuns));

        Assert.DoesNotContain("command", UITestCommandFilterLog.Entries);
        Assert.False(result.Command.Success);
        Assert.Equal("Short-circuited.", result.Command.Error);
    }

    [Fact]
    public async Task FilterShouldBeAbleToReplaceTheResult()
    {
        UICommandExecutionResult result = await InvokeAsync(nameof(UIFilteredCommandController.PlainCommand));

        Assert.True(result.Command.Success);

        ShowNotificationEffect notification = Assert.IsType<ShowNotificationEffect>(Assert.Single(result.Command.Effects));

        Assert.Equal("Added by a filter.", notification.Message.Key);
    }

    private static async Task<UICommandExecutionResult> InvokeAsync(string command, Action<UIApplicationBuilder>? configureApplication = null)
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: application =>
            {
                configureApplication?.Invoke(application);
                _ = application.Route<UIFilteredCommandView, UIFilteredCommandController>("/filtered-command");
            }
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(
            testHost.Host,
            "/filtered-command",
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
