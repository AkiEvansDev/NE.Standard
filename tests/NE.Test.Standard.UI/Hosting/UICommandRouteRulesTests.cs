using System;
using System.Collections.Frozen;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>The same controller behind a view that asks for a role; the controller and its commands ask for none.</summary>
[UIAuthorize("user")]
internal sealed class UITestRoleCommandView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.role-command";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.Click)));
}

/// <summary>A command that asks for an identity and no role of its own.</summary>
internal sealed class UITestSignedCommandController : UIControllerBase
{
    public int SignedCount { get; private set; }

    [UICommand]
    [UIAuthorize]
    internal void Signed()
        => SignedCount++;
}

internal sealed class UITestSignedCommandView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.signed-command";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UITestSignedCommandController.Signed)));
}

/// <summary>A controller its class opens to anyone; its command carries no attribute of its own.</summary>
[UIAllowAnonymous]
internal sealed class UITestOpenClassController : UIControllerBase
{
    [UICommand]
    internal void Open()
    {
    }
}

internal sealed class UITestOpenClassView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.open-class";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UITestOpenClassController.Open)));
}

/// <summary>A controller its class closes; its command carries no attribute of its own.</summary>
[UIAuthorize("admin")]
internal sealed class UITestClosedClassController : UIControllerBase
{
    [UICommand]
    internal void Closed()
    {
    }
}

internal sealed class UITestClosedClassView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.closed-class";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UITestClosedClassController.Closed)));
}

/// <summary>A base its pages share, opened to anyone.</summary>
[UIAllowAnonymous]
internal abstract class UITestOpenBaseView : UIViewBase
{
    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

/// <summary>A page asking for an identity over a base that opens it.</summary>
[UIAuthorize]
internal sealed class UITestClosedOverOpenView : UITestOpenBaseView, IUIViewDefinition
{
    public static string ViewKey => "test.closed-over-open";
}

/// <summary>A base asking for an identity.</summary>
[UIAuthorize]
internal abstract class UITestClosedBaseView : UIViewBase
{
    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

/// <summary>A page opening itself on purpose over a base that asks for an identity.</summary>
[UIAllowAnonymous]
internal sealed class UITestOpenOverClosedView : UITestClosedBaseView, IUIViewDefinition
{
    public static string ViewKey => "test.open-over-closed";
}

/// <summary>A page its base opens to anyone, meant for a controller that asks for a role.</summary>
internal sealed class UITestOpenPageView : UITestOpenBaseView, IUIViewDefinition
{
    public static string ViewKey => "test.open-page";
}

/// <summary>A page its base closes, meant for a controller that opens itself.</summary>
internal sealed class UITestClosedPageView : UITestClosedBaseView, IUIViewDefinition
{
    public static string ViewKey => "test.closed-page";
}

/// <summary>A controller that says both at once.</summary>
[UIAuthorize]
[UIAllowAnonymous]
internal sealed class UITestBothAttributesController : UIControllerBase
{
}

/// <summary>A command its base declaration opens to anyone.</summary>
internal class UITestOpenCommandController : UIControllerBase
{
    [UICommand]
    [UIAllowAnonymous]
    internal virtual void Run()
    {
    }
}

/// <summary>An override asking for an identity over the declaration that opens it.</summary>
internal sealed class UITestClosedOverrideController : UITestOpenCommandController
{
    [UICommand]
    [UIAuthorize]
    internal override void Run()
    {
    }
}

/// <summary>A command its base declaration closes.</summary>
internal class UITestClosedCommandController : UIControllerBase
{
    [UICommand]
    [UIAuthorize]
    internal virtual void Run()
    {
    }
}

/// <summary>An override opening on purpose the declaration that closes it.</summary>
internal sealed class UITestOpenedOverrideController : UITestClosedCommandController
{
    [UICommand]
    [UIAllowAnonymous]
    internal override void Run()
    {
    }
}

/// <summary>A command carrying both attributes on one declaration.</summary>
internal sealed class UITestBothAttributesCommandController : UIControllerBase
{
    [UICommand]
    [UIAuthorize]
    [UIAllowAnonymous]
    internal void Run()
    {
    }
}

/// <summary>A command holds the rules of the route it runs on, read from the store as its own are.</summary>
public sealed class UICommandRouteRulesTests
{
    /// <summary>The inherited <c>[UIAllowAnonymous]</c> would win and quietly open the page; the route is refused as it is built.</summary>
    [Fact]
    public void AViewAskingForAnIdentityOverABaseThatOpensItIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestClosedOverOpenView>("/closed-over-open")).Dispose());

        Assert.Contains(nameof(UITestClosedOverOpenView), error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestOpenBaseView), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AControllerCarryingBothAttributesIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestAnonymousCommandView, UITestBothAttributesController>("/both")).Dispose());

        Assert.Contains(nameof(UITestBothAttributesController), error.Message, StringComparison.Ordinal);
    }

    /// <summary>The open view would win over the closed controller, and its commands would run for anyone.</summary>
    [Fact]
    public void AnOpenViewOverAControllerAskingForARoleIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestOpenPageView, UITestClosedClassController>("/open-page")).Dispose());

        Assert.Contains(nameof(UITestOpenPageView), error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestClosedClassController), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AClosedViewOverAControllerOpeningItselfIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestClosedPageView, UITestOpenClassController>("/closed-page")).Dispose());

        Assert.Contains(nameof(UITestClosedPageView), error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(UITestOpenClassController), error.Message, StringComparison.Ordinal);
    }

    /// <summary>A derived page opening itself over a closed base means it: the route is built, and open.</summary>
    [Fact]
    public async Task AViewOpeningItselfOverABaseThatAsksForAnIdentityStandsOpen()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestOpenOverClosedView>("/open-over-closed"));

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(new UINavigationRequest { Route = "/open-over-closed" }, new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab-1", Credential = UITestSessionResolver.AnonymousCredential }, UIViewRequestPhase.Open, TestContext.Current.CancellationToken);

        Assert.True(resolution.Route.AllowAnonymous);
    }

    [Fact]
    public void AnOverrideAskingForAnIdentityOverADeclarationThatOpensItIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIControllerBase.DeclaresCommand(typeof(UITestClosedOverrideController), nameof(UITestClosedOverrideController.Run)));

        Assert.Contains($"{nameof(UITestClosedOverrideController)}.{nameof(UITestClosedOverrideController.Run)}", error.Message, StringComparison.Ordinal);
        Assert.Contains($"{nameof(UITestOpenCommandController)}.{nameof(UITestOpenCommandController.Run)}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACommandCarryingBothAttributesIsRefused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIControllerBase.DeclaresCommand(typeof(UITestBothAttributesCommandController), nameof(UITestBothAttributesCommandController.Run)));

        Assert.Contains(nameof(UITestBothAttributesCommandController), error.Message, StringComparison.Ordinal);
    }

    /// <summary>The declaration it overrides asks for an identity, the override opens it on purpose: the command stands.</summary>
    [Fact]
    public void AnOverrideOpeningADeclarationThatAsksForAnIdentityStands()
        => Assert.True(UIControllerBase.DeclaresCommand(typeof(UITestOpenedOverrideController), nameof(UITestOpenedOverrideController.Run)));

    [Fact]
    public async Task ARoleRevokedFromTheSessionStopsTheOpenPagesCommandsWhenOnlyTheViewAsksForIt()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestRoleCommandView, UITestController>("/role-view")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/role-view", "tab-1");

        Assert.True((await ClickAsync(testHost, resolution)).Command.Success);

        await RevokeRolesAsync(testHost, resolution);

        Assert.False((await ClickAsync(testHost, resolution)).Command.Success);
    }

    [Fact]
    public async Task ARoleRevokedFromTheSessionStopsTheOpenPagesCommandsWhenOnlyTheRouteRequiresIt()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestAnonymousCommandView, UITestController>(
                "/role-route",
                static route => route.Require(new UIAccessRule { Roles = ["user"] })
            )
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/role-route", "tab-1");

        Assert.True((await ClickAsync(testHost, resolution)).Command.Success);

        await RevokeRolesAsync(testHost, resolution);

        Assert.False((await ClickAsync(testHost, resolution)).Command.Success);
    }

    /// <summary>Under the open default policy, an unannotated route that requires a rule is closed all the same.</summary>
    [Fact]
    public async Task ARouteThatRequiresARuleRefusesAnAnonymousSession()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestAnonymousCommandView, UITestController>(
                "/role-route",
                static route => route.Require(new UIAccessRule { Roles = ["user"] })
            )
        );

        _ = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/role-route" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab-1", Credential = UITestSessionResolver.AnonymousCredential },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        ));
    }

    /// <summary>An open route's rules are not the page's, so a command on it answers to its own alone.</summary>
    [Fact]
    public async Task AnOpenRoutesRulesDoNotHoldForItsCommands()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestSignedCommandView, UITestSignedCommandController>(
                "/open-route",
                static route => route.Require(new UIAccessRule { Roles = ["admin"] }).AllowAnonymous()
            )
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/open-route", "tab-1");

        Assert.True((await InvokeAsync(testHost, resolution, nameof(UITestSignedCommandController.Signed))).Command.Success);
    }

    /// <summary>The route closed over an open controller: the class attribute reaches the command only through the route.</summary>
    [Fact]
    public async Task ARouteThatRequiresARuleHoldsTheCommandsOfAControllerItsClassOpens()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestOpenClassView, UITestOpenClassController>(
                "/closed-route",
                static route => route.Require(new UIAccessRule { Roles = ["user"] })
            )
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/closed-route", "tab-1");

        Assert.True((await InvokeAsync(testHost, resolution, nameof(UITestOpenClassController.Open))).Command.Success);

        await RevokeRolesAsync(testHost, resolution);

        Assert.False((await InvokeAsync(testHost, resolution, nameof(UITestOpenClassController.Open))).Command.Success);
    }

    /// <summary>The route opened over a closed controller: its commands follow the route, not the class attribute.</summary>
    [Fact]
    public async Task ARouteOpenedOverAControllerItsClassClosesLetsItsCommandsRun()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureApplication: static application => _ = application.Route<UITestClosedClassView, UITestClosedClassController>(
                "/opened-route",
                static route => route.AllowAnonymous()
            )
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/opened-route", "tab-1", credential: "anonymous");

        Assert.False(resolution.ViewResolution.Session.IsAuthenticated);
        Assert.True((await InvokeAsync(testHost, resolution, nameof(UITestClosedClassController.Closed))).Command.Success);
    }

    /// <summary>By default a value write reads the session the touch reads, as a command does, and a page its route no longer admits ends.</summary>
    [Fact]
    public async Task UnderTheRecheckARoleRevokedInTheStoreEndsThePageAtItsNextValueWrite()
    {
        using UITestHost testHost = CreateRecheckHost(recheck: null);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/role-route", "tab-1");

        await RevokeRolesAsync(testHost, resolution);

        ServerChangeSet answered = await WriteNothingAsync(testHost, resolution);

        Assert.Empty(answered.Updates);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => WriteNothingAsync(testHost, resolution));
    }

    /// <summary>Turned off, a change made straight in the store is the next command's to find, and a value write goes on.</summary>
    [Fact]
    public async Task WithoutTheRecheckAValueWriteGoesOnAfterARoleIsRevokedInTheStore()
    {
        using UITestHost testHost = CreateRecheckHost(recheck: false);

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/role-route", "tab-1");

        await RevokeRolesAsync(testHost, resolution);

        _ = await WriteNothingAsync(testHost, resolution);
        _ = await WriteNothingAsync(testHost, resolution);

        Assert.False((await ClickAsync(testHost, resolution)).Command.Success);
    }

    /// <summary>A host whose pages re-check their route as <paramref name="recheck"/> says; null leaves the default.</summary>
    private static UITestHost CreateRecheckHost(bool? recheck)
        => UITestHostFactory.Create(
            configureApplication: application =>
            {
                if (recheck is bool set)
                    _ = application.ConfigureSecurity(security => security.RecheckRouteOnActivity = set);

                _ = application.ConfigureSessions(static sessions => sessions.TouchResolution = TimeSpan.Zero);
                _ = application.Route<UITestAnonymousCommandView, UITestController>("/role-route", static route => route.Require(new UIAccessRule { Roles = ["user"] }));
            }
        );

    private static Task<ServerChangeSet> WriteNothingAsync(UITestHost testHost, RuntimeResolution resolution)
        => testHost.Host.ProcessChangeSetAsync(resolution.Handle, new ClientChangeSet { Updates = [] }, TestContext.Current.CancellationToken);

    private static async Task RevokeRolesAsync(UITestHost testHost, RuntimeResolution resolution)
    {
        var updated = await testHost.Services
            .GetRequiredService<IUserSessionStore>()
            .TryUpdateAsync(resolution.Handle.Session.SessionId, static session => session with { Roles = FrozenSet<string>.Empty }, TestContext.Current.CancellationToken)
            .ConfigureAwait(false);

        Assert.True(updated);
    }

    private static Task<UICommandExecutionResult> ClickAsync(UITestHost testHost, RuntimeResolution resolution)
        => InvokeAsync(testHost, resolution, nameof(UITestController.Click));

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution resolution, string command)
    {
        CompiledUIEvent compiledEvent = resolution.CompiledView.Events.All
            .Single(candidate => string.Equals(candidate.Command, command, StringComparison.Ordinal));

        return testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );
    }
}
