using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A controller that holds unsaved work keeps its reader from leaving unasked: the flag is part of the page's state, a leave the
/// page starts asks the controller's hook, and a command that clears the flag and navigates carries the cleared state ahead of its
/// navigation, so the page never asks about it again.
/// </summary>
public sealed class UILeaveGuardTests
{
    private const string OwnRoute = "/leave-own";
    private const string DefaultRoute = "/leave-default";
    private const string Target = "/elsewhere?id=7#notes";

    [Fact]
    public async Task TheFlagReachesThePageAsTheControllerSetsIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        // Pushed through the dispatcher ahead of the answer.
        Assert.True(result.Changes.IsEmpty);

        ServerPageUIUpdate page = Assert.Single(testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates.OfType<ServerPageUIUpdate>());

        Assert.True(page.HoldsUnsavedWork);
    }

    /// <summary>What a render paints and an attach starts from carries the flag while the page holds work, and says nothing otherwise.</summary>
    [Fact]
    public async Task TheFirstRenderAndEveryAttachCarryTheFlagWhileWorkIsHeld()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        IUIRuntime runtime = resolution.Runtime!;

        ServerChangeSet clean = await runtime.BuildInitialChangeSetAsync([], TestContext.Current.CancellationToken);

        Assert.Empty(clean.Updates.OfType<ServerPageUIUpdate>());

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        ServerChangeSet render = await runtime.BuildInitialChangeSetAsync([], TestContext.Current.CancellationToken);
        ServerChangeSet attach = await runtime.BuildAttachChangesAsync(resolution.Handle.Instance.Id, [], since: null, TestContext.Current.CancellationToken);

        Assert.True(Assert.Single(render.Updates.OfType<ServerPageUIUpdate>()).HoldsUnsavedWork);
        Assert.True(Assert.Single(attach.Updates.OfType<ServerPageUIUpdate>()).HoldsUnsavedWork);
    }

    /// <summary>
    /// "Save" clears the flag and navigates: the answer carries the cleared state after everything else, so the page reads the
    /// navigation against it, whichever way the flag's own update travels.
    /// </summary>
    [Fact]
    public async Task ACommandThatClearsTheFlagAndNavigatesCarriesTheClearedStateAheadOfTheNavigation()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult saved = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.SaveAndLeave));

        _ = Assert.IsType<NavigateEffect>(Assert.Single(saved.Command.Effects));
        Assert.False(Assert.IsType<ServerPageUIUpdate>(saved.Changes.Updates[^1]).HoldsUnsavedWork);
    }

    [Fact]
    public async Task ANavigationWhileWorkIsHeldCarriesTheHeldStateSoThePageAsks()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.GoElsewhere));

        Assert.True(Assert.IsType<ServerPageUIUpdate>(result.Changes.Updates[^1]).HoldsUnsavedWork);
    }

    /// <summary>
    /// A navigation pushed outside a command (<c>Context.SendEffectsAsync</c>) carries the page's state ahead of it as a command's
    /// answer does, so the page decides it by what the controller holds now.
    /// </summary>
    [Fact]
    public async Task ANavigationPushedOutsideACommandCarriesThePageStateAheadOfIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);
        UITestUpdateSink sink = testHost.Services.GetRequiredService<UITestUpdateSink>();

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));
        sink.Clear();

        await controller.Context.SendEffectsAsync([new NavigateEffect("/elsewhere")], TestContext.Current.CancellationToken);

        UICommandExecutionResult pushed = Assert.Single(sink.CommandResults).Result;

        _ = Assert.IsType<NavigateEffect>(Assert.Single(pushed.Command.Effects));
        Assert.True(Assert.IsType<ServerPageUIUpdate>(pushed.Changes.Updates[^1]).HoldsUnsavedWork);
    }

    /// <summary>
    /// A page that signs out while it holds unsaved work leaves unasked: its session is gone, so nothing it holds can be saved, and
    /// a dialog asking would have only commands the ended session refuses.
    /// </summary>
    [Fact]
    public async Task SigningOutWhileWorkIsHeldLetsTheWorkGoSoTheNavigationIsNotAsked()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.SignOutAsync));

        _ = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));
        Assert.False(Assert.IsType<ServerPageUIUpdate>(result.Changes.Updates[^1]).HoldsUnsavedWork);
        Assert.False(controller.HoldsUnsavedWork);
    }

    [Fact]
    public async Task SigningOutWithoutTheHostsSessionsStillLetsTheWorkGo()
    {
        using UITestHost testHost = CreateHost(services => services.RemoveAll<IUISessions>());
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);

        Assert.Null(testHost.Services.GetService<IUISessions>());

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult result = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.SignOutAsync));

        _ = Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects));
        Assert.False(Assert.IsType<ServerPageUIUpdate>(result.Changes.Updates[^1]).HoldsUnsavedWork);
        Assert.False(controller.HoldsUnsavedWork);
    }

    /// <summary>A command with no navigation carries the page's state only as it changed: nothing is added to an ordinary answer.</summary>
    [Fact]
    public async Task ACommandThatDoesNotNavigateCarriesNoExtraState()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult again = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        Assert.Empty(again.Changes.Updates.OfType<ServerPageUIUpdate>());
    }

    [Fact]
    public async Task ALeaveWhileWorkIsHeldIsTheHooksToAnswerAndItsEffectsComeBackInTheAnswer()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));
        testHost.Services.GetRequiredService<UITestUpdateSink>().Clear();

        UICommandExecutionResult result = await testHost.Host.RequestLeaveAsync(resolution.Handle, Target, TestContext.Current.CancellationToken);

        Assert.Equal([Target], controller.Asked);
        Assert.True(result.Command.Success);
        Assert.Equal("leave", Assert.IsType<OpenDialogEffect>(Assert.Single(result.Command.Effects)).DialogKey);

        // Never pushed: the page runs them as the leave's own, so a navigation among them is not asked about again.
        Assert.Empty(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
    }

    /// <summary>The page asked on a state the server no longer holds: the answer is the navigation itself, and the hook hears nothing.</summary>
    [Fact]
    public async Task ALeaveWithNothingHeldIsAnsweredWithTheNavigation()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);

        UICommandExecutionResult result = await testHost.Host.RequestLeaveAsync(resolution.Handle, Target, TestContext.Current.CancellationToken);

        Assert.Empty(controller.Asked);
        Assert.Equal(Target, Assert.IsType<NavigateEffect>(Assert.Single(result.Command.Effects)).Request.Route);
    }

    [Fact]
    public async Task AControllerThatDoesNotAnswerLeavesItToTheFrameworksOwnQuestion()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, DefaultRoute, "tab-1");

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveDefaultController.Edit));

        UICommandExecutionResult result = await testHost.Host.RequestLeaveAsync(resolution.Handle, Target, TestContext.Current.CancellationToken);

        Assert.Equal(Target, Assert.IsType<ConfirmLeaveEffect>(Assert.Single(result.Command.Effects)).Target);
    }

    /// <summary>A hook that throws is reported as a failed command is, and the reader is still asked, in the framework's words.</summary>
    [Fact]
    public async Task AHookThatFailsIsReportedAndTheFrameworkAsksInItsPlace()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));
        controller.FailsToAnswer = true;

        UICommandExecutionResult result = await testHost.Host.RequestLeaveAsync(resolution.Handle, Target, TestContext.Current.CancellationToken);

        Assert.False(result.Command.Success);
        Assert.Contains(result.Command.Effects, effect => effect is ShowNotificationEffect);
        Assert.Equal(Target, Assert.IsType<ConfirmLeaveEffect>(result.Command.Effects[^1]).Target);
    }

    [Theory]
    [InlineData("https://elsewhere.example/")]
    [InlineData("//elsewhere.example/")]
    [InlineData("elsewhere")]
    public async Task ALeaveForAnotherSiteIsRefused(string target)
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        _ = await Assert.ThrowsAsync<ArgumentException>(() => testHost.Host.RequestLeaveAsync(resolution.Handle, target, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A background save that leaves, ending after its page attached again over a new connection: the result reaches that page without
    /// the old connection's copy of the changes, but with the cleared state ahead of its navigation, which its snapshot never held.
    /// </summary>
    [Fact]
    public async Task ABackgroundSaveHeardByThePageAttachedAgainCarriesTheClearedState()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");
        UILeaveOwnController controller = Assert.IsType<UILeaveOwnController>(resolution.Runtime!.Controller);
        CompiledUIEvent save = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UILeaveOwnController.SaveInBackgroundAndLeaveAsync));

        _ = await InvokeAsync(testHost, resolution, nameof(UILeaveOwnController.Edit));

        UICommandExecutionResult accepted = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = save.Id, RequestId = 7 }, TestContext.Current.CancellationToken);

        Assert.True(accepted.Accepted);
        Assert.True(testHost.Host.DetachRuntime(resolution.Handle));

        RuntimeResolution again = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, OwnRoute, "tab-1");

        Assert.Same(resolution.Runtime, again.Runtime);

        controller.ReleaseSave();

        (UIHandle handle, UICommandExecutionResult pushed) = await testHost.Updates.WaitForCommandResultAsync(TestContext.Current.CancellationToken);

        Assert.Equal(7, pushed.RequestId);
        Assert.Equal(again.Handle.Instance.Id, handle.Instance.Id);
        _ = Assert.IsType<NavigateEffect>(Assert.Single(pushed.Command.Effects));
        Assert.False(Assert.IsType<ServerPageUIUpdate>(Assert.Single(pushed.Changes.Updates)).HoldsUnsavedWork);
    }

    private static UITestHost CreateHost(Action<IServiceCollection>? configureServices = null)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                _ = services.AddTransient(_ => new UILeaveOwnController());
                _ = services.AddTransient(_ => new UILeaveDefaultController());
                configureServices?.Invoke(services);
            },
            configureApplication: application =>
            {
                _ = application.Route<UILeaveOwnView, UILeaveOwnController>(OwnRoute);
                _ = application.Route<UILeaveDefaultView, UILeaveDefaultController>(DefaultRoute);
            }
        );

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, command);

        return testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id, DynamicParameters = [] }, TestContext.Current.CancellationToken);
    }
}

internal sealed class UILeaveOwnView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.leave-own";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UILeaveOwnController.Edit)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILeaveOwnController.SaveAndLeave)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILeaveOwnController.SaveInBackgroundAndLeaveAsync)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILeaveOwnController.GoElsewhere)))
            .AddChild(new ButtonComponent().OnClick(nameof(UILeaveOwnController.SignOutAsync)));

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "leave", Content = new ContainerComponent() }];
}

internal sealed class UILeaveDefaultView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.leave-default";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(new ButtonComponent().OnClick(nameof(UILeaveDefaultController.Edit)));
}

/// <summary>An editor that asks in its own dialog, and records every leave it was asked about.</summary>
internal sealed class UILeaveOwnController : UIControllerBase
{
    private readonly List<string> _asked = [];
    private readonly TaskCompletionSource _releaseSave = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<string> Asked => _asked;

    internal bool FailsToAnswer { get; set; }

    [UICommand]
    public void Edit()
        => HoldsUnsavedWork = true;

    [UICommand]
    public UICommandResult SaveAndLeave()
    {
        HoldsUnsavedWork = false;

        return UICommandResult.Ok([new NavigateEffect("/elsewhere")]);
    }

    /// <summary>A save that runs in the background, held until the test lets it finish, then leaves.</summary>
    [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
    public async Task<UICommandResult> SaveInBackgroundAndLeaveAsync(CancellationToken cancellationToken)
    {
        await _releaseSave.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        HoldsUnsavedWork = false;

        return UICommandResult.Ok([new NavigateEffect("/elsewhere")]);
    }

    public void ReleaseSave()
        => _releaseSave.SetResult();

    [UICommand]
    public static UICommandResult GoElsewhere()
        => UICommandResult.Ok([new NavigateEffect("/elsewhere")]);

    [UICommand]
    public async Task<UICommandResult> SignOutAsync(CancellationToken cancellationToken)
    {
        await Context.SignOutAsync(cancellationToken).ConfigureAwait(false);

        return UICommandResult.Ok([new NavigateEffect("/sign-in")]);
    }

    protected override Task<UICommandResult> OnLeaveRequestedAsync(string target, CancellationToken cancellationToken)
    {
        if (FailsToAnswer)
            throw new InvalidOperationException("The draft store did not answer.");

        _asked.Add(target);

        return Task.FromResult(UICommandResult.Ok([new OpenDialogEffect("leave")]));
    }
}

/// <summary>An editor that leaves the question to the framework.</summary>
internal sealed class UILeaveDefaultController : UIControllerBase
{
    [UICommand]
    public void Edit()
        => HoldsUnsavedWork = true;
}
