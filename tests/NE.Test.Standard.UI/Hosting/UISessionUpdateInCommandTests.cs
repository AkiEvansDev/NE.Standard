using System;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A command that takes away its own session's roles, as a "leave the organisation" does.</summary>
internal sealed class UIDropRolesController : UIControllerBase
{
    [UICommand]
    public async Task DropRoles(CancellationToken cancellationToken)
        => await Context.UpdateSessionAsync(static session => session with { Roles = FrozenSet<string>.Empty }, cancellationToken).ConfigureAwait(false);

    /// <summary>Goes on after the change, long enough for anything that would send its page away under it to do so first.</summary>
    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    public async Task DropRolesInBackground(CancellationToken cancellationToken)
    {
        await Context.UpdateSessionAsync(static session => session with { Roles = FrozenSet<string>.Empty }, cancellationToken).ConfigureAwait(false);
        await Task.Delay(200, cancellationToken).ConfigureAwait(false);
    }

    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    public async Task<UICommandResult> DropRolesAndFailInBackground(CancellationToken cancellationToken)
    {
        await Context.UpdateSessionAsync(static session => session with { Roles = FrozenSet<string>.Empty }, cancellationToken).ConfigureAwait(false);

        return UICommandResult.Fail("Role change ended with a warning.");
    }
}

internal sealed class UIDropRolesOpenView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.drop-roles-open";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UIDropRolesController.DropRoles)));
}

[UIAuthorize("user")]
internal sealed class UIDropRolesGuardedView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.drop-roles-guarded";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UIDropRolesController.DropRoles)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIDropRolesController.DropRolesInBackground)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIDropRolesController.DropRolesAndFailInBackground)));
}

/// <summary>
/// A session changed by a command's own code reaches every page of it as a change from outside does: each holds the new session, and
/// one whose route it no longer passes ends — the page that ran the command once its command answered.
/// </summary>
public sealed class UISessionUpdateInCommandTests
{
    [Fact]
    public async Task AnotherTabOnARouteTheSessionNoLongerPassesEnds()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution open = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-open", "tab-1");
        RuntimeResolution guarded = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-guarded", "tab-2");

        UICommandExecutionResult result = await DropRolesAsync(testHost, open);

        Assert.True(result.Command.Success);
        Assert.True(guarded.Runtime!.IsStopped);
        Assert.False(open.Runtime!.IsStopped);

        (UIHandle viewer, UICommandExecutionResult sent) = Assert.Single(testHost.Updates.CommandResults);

        Assert.Equal(guarded.Handle.Instance.Id, viewer.Instance.Id);
        Assert.Equal("/drop-guarded", Assert.IsType<NavigateEffect>(Assert.Single(sent.Command.Effects)).Request.Route);
    }

    [Fact]
    public async Task AnotherTabHoldsTheChangedSession()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution first = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-open", "tab-1");
        RuntimeResolution second = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-open", "tab-2");

        _ = await DropRolesAsync(testHost, first);

        Assert.Empty(second.Handle.Session.Roles);
        Assert.False(second.Runtime!.IsStopped);
    }

    /// <summary>
    /// The tab that ran the command is sent away by its command's own answer, never by a push that could reach it first.
    /// </summary>
    [Fact]
    public async Task TheTabThatDroppedItsRoleIsSentAwayByItsOwnAnswer()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution guarded = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-guarded", "tab-1");

        UICommandExecutionResult result = await DropRolesAsync(testHost, guarded, nameof(UIDropRolesController.DropRoles));

        await WaitUntilStoppedAsync(guarded);

        Assert.Empty(PushesTo(testHost, guarded));
        Assert.True(result.Command.Success);
        Assert.Equal("/drop-guarded", Assert.Single(result.Command.Effects.OfType<NavigateEffect>()).Request.Route);
    }

    /// <summary>A background command's result reaches its tab, and that same result sends the tab away: nothing goes ahead of it.</summary>
    [Fact]
    public async Task ABackgroundCommandsResultReachesItsTabBeforeItIsSentAway()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution guarded = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-guarded", "tab-1");
        CompiledUIEvent pressed = UITestHostFactory.GetEvent(guarded.CompiledView, nameof(UIDropRolesController.DropRolesInBackground));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(guarded.Handle, new UICommandRequest { EventId = pressed.Id, RequestId = 1 }, TestContext.Current.CancellationToken);

        await WaitUntilStoppedAsync(guarded);

        UICommandExecutionResult result = Assert.Single(PushesTo(testHost, guarded));

        Assert.True(accepted.Accepted);
        Assert.Equal(1, result.RequestId);
        Assert.True(result.Command.Success);
        Assert.Equal("/drop-guarded", Assert.Single(result.Command.Effects.OfType<NavigateEffect>()).Request.Route);
    }

    [Fact]
    public async Task AFailingBackgroundCommandThatDroppedItsRoleStillSendsItsTabAway()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution guarded = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/drop-guarded", "tab-1");
        CompiledUIEvent pressed = UITestHostFactory.GetEvent(guarded.CompiledView, nameof(UIDropRolesController.DropRolesAndFailInBackground));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(guarded.Handle, new UICommandRequest { EventId = pressed.Id, RequestId = 2 }, TestContext.Current.CancellationToken);
        await WaitUntilStoppedAsync(guarded);

        UICommandExecutionResult result = Assert.Single(PushesTo(testHost, guarded));

        Assert.True(accepted.Accepted);
        Assert.Equal(2, result.RequestId);
        Assert.False(result.Command.Success);
        Assert.Equal("/drop-guarded", Assert.Single(result.Command.Effects.OfType<NavigateEffect>()).Request.Route);
    }

    private static async Task WaitUntilStoppedAsync(RuntimeResolution resolution)
    {
        var started = Stopwatch.GetTimestamp();

        while (!resolution.Runtime!.IsStopped)
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "The page was never sent away.");

            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static UICommandExecutionResult[] PushesTo(UITestHost testHost, RuntimeResolution resolution)
        => [.. testHost.Updates.CommandResults.Where(pushed => pushed.Handle.Instance.Id == resolution.Handle.Instance.Id).Select(static pushed => pushed.Result)];

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureApplication: application => _ = application
                .Route<UIDropRolesOpenView, UIDropRolesController>("/drop-open")
                .Route<UIDropRolesGuardedView, UIDropRolesController>("/drop-guarded")
        );

    private static Task<UICommandExecutionResult> DropRolesAsync(UITestHost testHost, RuntimeResolution resolution, string command = nameof(UIDropRolesController.DropRoles))
    {
        CompiledUIEvent pressed = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = pressed.Id }, TestContext.Current.CancellationToken);
    }
}
