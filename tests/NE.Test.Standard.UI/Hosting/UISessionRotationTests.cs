using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Signs its session in from a press, or from the navigation of the page load that builds it (<c>?signIn</c>).</summary>
internal sealed class UISignInTestController : UIControllerBase
{
    public const string User = "ann";

    [UICommand]
    public Task SignIn(CancellationToken cancellationToken)
        => SignInAsync(cancellationToken);

    /// <summary>A press after the sign-in: the page goes on under the new id.</summary>
    [UICommand]
    public void Touch()
    {
    }

    /// <summary>Signs in from posted work, which runs once the press is answered.</summary>
    [UICommand]
    public void PostSignIn()
        => Context.Runtime.Post(SignInAsync);

    protected override Task OnNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        => navigation.TryGetParameter("signIn", out _) ? SignInAsync(cancellationToken) : Task.CompletedTask;

    /// <summary>Signs in from whatever flow calls it — outside a command, as a call from outside the page would.</summary>
    public Task SignInAsync(CancellationToken cancellationToken)
        => Context.SignInAsync(User, FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal), cancellationToken: cancellationToken).AsTask();
}

internal sealed class UISignInTestView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.sign-in-at-once";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UISignInTestController.SignIn)))
            .AddChild(new ButtonComponent().OnClick(nameof(UISignInTestController.Touch)))
            .AddChild(new ButtonComponent().OnClick(nameof(UISignInTestController.PostSignIn)));
}

/// <summary>
/// The session id's rotation: a sign-in moves the session to a new id at once, handing the new key to the signing-in page alone and
/// ending the old id's other pages unannounced; the rotation a principal brings writes the new id from what the store holds, never from
/// a read made before, and two loads rotate the session once.
/// </summary>
public sealed class UISessionRotationTests
{
    private const string PlantedId = "planted";

    /// <summary>The old id is gone the moment the sign-in returns, and the page goes on under the new one.</summary>
    [Fact]
    public async Task ASignInMovesTheSessionToANewIdAtOnce()
    {
        using UITestHost testHost = CreateSignInHost();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution page = await AttachSignInAsync(testHost, oldId, "tab-1");

        UICommandExecutionResult signedIn = await InvokeAsync(testHost, page, nameof(UISignInTestController.SignIn));
        UserSessionState? stored = await store.TryGetAsync(page.Handle.Session.SessionId, TestContext.Current.CancellationToken);

        Assert.True(signedIn.Command.Success);
        Assert.NotEqual(oldId, page.Handle.Session.SessionId);
        Assert.Null(await store.TryGetAsync(oldId, TestContext.Current.CancellationToken));
        Assert.NotNull(stored);
        Assert.True(stored.IsAuthenticated);
        Assert.Equal(UISignInTestController.User, stored.UserId);
        Assert.False(stored.PendingIdRotation);
        Assert.True((await InvokeAsync(testHost, page, nameof(UISignInTestController.Touch))).Command.Success);
    }

    /// <summary>
    /// Every other page of the old id ends, sent nothing: a page sent away would load under the old key, and the session that load is
    /// issued could reach the browser after the signed-in one.
    /// </summary>
    [Fact]
    public async Task TheOldIdsOtherPagesEndUnannounced()
    {
        using UITestHost testHost = CreateSignInHost();
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution signing = await AttachSignInAsync(testHost, oldId, "tab-1");
        RuntimeResolution other = await AttachSignInAsync(testHost, oldId, "tab-2");

        _ = await InvokeAsync(testHost, signing, nameof(UISignInTestController.SignIn));

        Assert.True(other.Runtime!.IsStopped);
        Assert.False(signing.Runtime!.IsStopped);
        Assert.DoesNotContain(testHost.Updates.CommandResults, pushed => pushed.Handle.Instance.Id == other.Handle.Instance.Id);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => InvokeAsync(testHost, other, nameof(UISignInTestController.Touch)));
    }

    /// <summary>
    /// Under <c>PerClient</c> another tab of the old id shares the signing-in page's runtime — perhaps another browser holding the old
    /// key: it is let go of, so it acts as nobody and is pushed nothing the signed-in page sees.
    /// </summary>
    [Fact]
    public async Task AnotherPageOnTheSignedInRuntimeIsLetGoOf()
    {
        using UITestHost testHost = CreateSignInHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution signing = await AttachSignInAsync(testHost, oldId, "tab-1");
        RuntimeResolution other = await AttachSignInAsync(testHost, oldId, "tab-2");

        Assert.Same(signing.Runtime, other.Runtime);

        _ = await InvokeAsync(testHost, signing, nameof(UISignInTestController.SignIn));

        Assert.False(signing.Runtime!.IsStopped);
        Assert.Equal(oldId, other.Handle.Session.SessionId);
        Assert.DoesNotContain(other.Handle, ((IUIRuntimeConnectionUpdater)signing.Runtime).ViewerHandles);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => InvokeAsync(testHost, other, nameof(UISignInTestController.Touch)));
        Assert.True((await InvokeAsync(testHost, signing, nameof(UISignInTestController.Touch))).Command.Success);
    }

    /// <summary>
    /// Outside a running command the page signing in is a guess — the last to attach — and under <c>PerClient</c> another page on the
    /// runtime may be another browser holding a planted key: the sign-in is refused, rather than hand that page the key.
    /// </summary>
    [Fact]
    public async Task ASignInFromOutsideIsRefusedWhileAnotherPageSharesTheRuntime()
    {
        using UITestHost testHost = CreateSignInHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution signing = await AttachSignInAsync(testHost, oldId, "tab-1");
        RuntimeResolution other = await AttachSignInAsync(testHost, oldId, "tab-2");
        UISignInTestController controller = Assert.IsType<UISignInTestController>(signing.Runtime!.Controller);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Context.Runtime.InvokeAsync(controller.SignInAsync, TestContext.Current.CancellationToken));

        Assert.NotNull(await store.TryGetAsync(oldId, TestContext.Current.CancellationToken));
        Assert.Equal(oldId, signing.Handle.Session.SessionId);
        Assert.Equal(oldId, other.Handle.Session.SessionId);
    }

    /// <summary>
    /// Posted work runs once its command is answered, in the flow of whichever work started the queue — perhaps another page's: under
    /// <c>PerClient</c> with another page on the runtime its sign-in is refused as a call from outside is.
    /// </summary>
    [Fact]
    public async Task ASignInFromPostedWorkIsRefusedWhileAnotherPageSharesTheRuntime()
    {
        using UITestHost testHost = CreateSignInHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution signing = await AttachSignInAsync(testHost, oldId, "tab-1");
        RuntimeResolution other = await AttachSignInAsync(testHost, oldId, "tab-2");

        Assert.True((await InvokeAsync(testHost, signing, nameof(UISignInTestController.PostSignIn))).Command.Success);

        await Assert.IsAssignableFrom<UIRuntime>(signing.Runtime).WhenPostedRanAsync();

        Assert.NotNull(await store.TryGetAsync(oldId, TestContext.Current.CancellationToken));
        Assert.Equal(oldId, signing.Handle.Session.SessionId);
        Assert.Equal(oldId, other.Handle.Session.SessionId);
    }

    /// <summary>With the page alone on its runtime, a sign-in from outside its commands is that page's.</summary>
    [Fact]
    public async Task ASignInFromOutsideSignsInThePageAloneOnItsRuntime()
    {
        using UITestHost testHost = CreateSignInHost(static application => _ = application.ConfigurePersistence(static options => options.Lifetime = UIRuntimeLifetime.PerClient));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution page = await AttachSignInAsync(testHost, oldId, "tab-1");
        UISignInTestController controller = Assert.IsType<UISignInTestController>(page.Runtime!.Controller);

        await controller.Context.Runtime.InvokeAsync(controller.SignInAsync, TestContext.Current.CancellationToken);

        Assert.NotEqual(oldId, page.Handle.Session.SessionId);
        Assert.Null(await store.TryGetAsync(oldId, TestContext.Current.CancellationToken));
        Assert.True((await store.TryGetAsync(page.Handle.Session.SessionId, TestContext.Current.CancellationToken))?.IsAuthenticated);
    }

    /// <summary>
    /// A press on another page of the old id that finds it gone while the sign-in is under way ends that id's runtimes — never the
    /// signing page's, which moved to the new id before the old one went: someone sharing a planted id cannot end it mid-move.
    /// </summary>
    [Fact]
    public async Task AnotherPageFindingTheOldIdGoneDoesNotEndTheSigningPage()
    {
        RemovingSessionStore store = new();
        using UITestHost testHost = CreateSignInHost(store: store);
        var oldId = await OpenSignInAsync(testHost);
        RuntimeResolution signing = await AttachSignInAsync(testHost, oldId, "tab-1");
        RuntimeResolution other = await AttachSignInAsync(testHost, oldId, "tab-2");

        store.AfterRemove = async removed =>
        {
            if (removed == oldId)
                _ = await Record.ExceptionAsync(() => InvokeAsync(testHost, other, nameof(UISignInTestController.Touch))).ConfigureAwait(false);
        };

        UICommandExecutionResult signedIn = await InvokeAsync(testHost, signing, nameof(UISignInTestController.SignIn));

        Assert.True(signedIn.Command.Success);
        Assert.NotEqual(oldId, signing.Handle.Session.SessionId);
        Assert.False(signing.Runtime!.IsStopped);
        Assert.True(other.Runtime!.IsStopped);
        Assert.True((await InvokeAsync(testHost, signing, nameof(UISignInTestController.Touch))).Command.Success);
    }

    /// <summary>
    /// A sign-in the controller makes as a page load's render builds its runtime moves the runtime with it, and leaves the key for that
    /// render's response, the one that can hand it out; nothing is pushed.
    /// </summary>
    [Fact]
    public async Task ASignInDuringARenderLeavesTheKeyForThatRender()
    {
        using UITestHost testHost = CreateSignInHost();
        var oldId = await OpenSignInAsync(testHost);
        UIViewResolution view = await ResolveSignInAsync(testHost, oldId, UIViewRequestPhase.Open, new UINavigationRequest { Route = "/sign-in", Parameters = new Dictionary<string, object?> { ["signIn"] = "1" } });
        var pageId = Guid.NewGuid().ToString("N");

        RuntimeResolution rendered = await testHost.Host.AttachRuntimeAsync(view, new UIInstance { Id = pageId, WindowId = pageId, PageId = pageId, Navigation = view.Navigation }, TestContext.Current.CancellationToken);
        UISessionSecret? key = testHost.Host.TakeRenderKey(rendered.Handle);

        Assert.NotNull(key);
        Assert.Equal(key.SessionId, rendered.Handle.Session.SessionId);
        Assert.NotEqual(oldId, key.SessionId);
        Assert.True(rendered.Handle.Session.IsAuthenticated);
        Assert.Null(testHost.Host.TakeRenderKey(rendered.Handle));
        Assert.Empty(testHost.Host.RuntimeStore.GetSessionKeys(oldId));
        _ = Assert.Single(testHost.Host.RuntimeStore.GetSessionKeys(key.SessionId));
        Assert.Empty(testHost.Updates.CommandResults);
    }

    [Fact]
    public async Task ASessionEndedWhileItsIdRotatesIsNotBroughtBack()
    {
        RotatingSessionStore store = await PlantAsync();
        using UITestHost testHost = CreateHost(store);

        store.AfterNextSave = _ => store.RemoveAsync(PlantedId, TestContext.Current.CancellationToken).AsTask();

        UIViewResolution resolution = await OpenAsync(testHost);

        Assert.False(resolution.Session.IsAuthenticated);
        Assert.NotEqual(PlantedId, resolution.Session.SessionId);
        Assert.Empty(await store.FindByUserAsync("ann", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ARoleRevokedWhileTheIdRotatesHoldsForTheNewId()
    {
        RotatingSessionStore store = await PlantAsync();
        using UITestHost testHost = CreateHost(store);

        store.AfterNextSave = async saved => _ = await store.TryUpdateAsync(PlantedId, static session => session with { Roles = FrozenSet<string>.Empty }, TestContext.Current.CancellationToken).ConfigureAwait(false);

        UIViewResolution resolution = await OpenAsync(testHost);

        UserSessionState? rotated = await store.TryGetAsync(resolution.Session.SessionId, TestContext.Current.CancellationToken);

        Assert.NotEqual(PlantedId, resolution.Session.SessionId);
        Assert.NotNull(rotated);
        Assert.Empty(rotated.Roles);
        Assert.Empty(resolution.Session.Roles);
        Assert.Null(await store.TryGetAsync(PlantedId, TestContext.Current.CancellationToken));
    }

    /// <summary>A second load of the old id while the first rotates it goes on with that id, and makes no second session.</summary>
    [Fact]
    public async Task TwoLoadsOfOneSessionRotateItOnce()
    {
        RotatingSessionStore store = await PlantAsync();
        using UITestHost testHost = CreateHost(store);
        UIViewResolution? concurrent = null;

        store.AfterNextSave = async saved => concurrent = await OpenAsync(testHost).ConfigureAwait(false);

        UIViewResolution resolution = await OpenAsync(testHost);

        Assert.NotNull(concurrent);
        Assert.Equal(PlantedId, concurrent.Session.SessionId);
        Assert.Equal(resolution.Session.SessionId, Assert.Single(await store.FindByUserAsync("ann", TestContext.Current.CancellationToken)));
    }

    private static UITestHost CreateHost(RotatingSessionStore store)
        => UITestHostFactory.Create(configureServices: services =>
        {
            _ = services.AddSingleton<IUserSessionStore>(store);
            _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
        });

    private static UITestHost CreateSignInHost(Action<UIApplicationBuilder>? configure = null, IUserSessionStore? store = null)
        => UITestHostFactory.Create(
            configureServices: services =>
            {
                if (store is not null)
                    _ = services.AddSingleton(store);
            },
            configureApplication: application =>
            {
                configure?.Invoke(application);

                _ = application.Route<UISignInTestView, UISignInTestController>("/sign-in", static route => route.AllowAnonymous());
            }
        );

    /// <summary>A first page load's session: anonymous, under an id the store issued.</summary>
    private static async Task<string> OpenSignInAsync(UITestHost testHost)
        => (await ResolveSignInAsync(testHost, sessionId: null, UIViewRequestPhase.Open).ConfigureAwait(false)).Session.SessionId;

    private static Task<UIViewResolution> ResolveSignInAsync(UITestHost testHost, string? sessionId, UIViewRequestPhase phase, UINavigationRequest? navigation = null)
        => testHost.Host.ResolveViewAsync(
            navigation ?? new UINavigationRequest { Route = "/sign-in" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab" },
            phase,
            TestContext.Current.CancellationToken
        );

    private static async Task<RuntimeResolution> AttachSignInAsync(UITestHost testHost, string sessionId, string tab)
    {
        UIViewResolution view = await ResolveSignInAsync(testHost, sessionId, UIViewRequestPhase.Attach).ConfigureAwait(false);

        return await testHost.Host.AttachRuntimeAsync(view, tab, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static Task<UICommandExecutionResult> InvokeAsync(UITestHost testHost, RuntimeResolution page, string command)
    {
        CompiledUIEvent pressed = UITestHostFactory.GetEvent(page.Runtime!.View, command);

        return testHost.Host.ProcessEventAsync(page.Handle, new UICommandRequest { EventId = pressed.Id }, TestContext.Current.CancellationToken);
    }

    /// <summary>A store holding a session just signed in, its id still to rotate.</summary>
    private static async Task<RotatingSessionStore> PlantAsync()
    {
        RotatingSessionStore store = new();
        DateTime utcNow = DateTime.UtcNow;

        await store.SaveAsync(new UserSessionState
        {
            SessionId = PlantedId,
            Language = "en",
            IsAuthenticated = true,
            UserId = "ann",
            Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal),
            PendingIdRotation = true,
            CreatedAtUtc = utcNow,
            LastSeenAtUtc = utcNow
        }, TestContext.Current.CancellationToken).ConfigureAwait(false);

        return store;
    }

    private static Task<UIViewResolution> OpenAsync(UITestHost testHost)
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = PlantedId, ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

    /// <summary>A store that lets another request's work land right after each removal — a sign-in letting the old id go.</summary>
    private sealed class RemovingSessionStore : DelegatingSessionStore
    {
        public Func<string, Task>? AfterRemove { get; set; }

        public override async ValueTask RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            await Inner.RemoveAsync(sessionId, cancellationToken).ConfigureAwait(false);

            if (AfterRemove is { } meanwhile)
            {
                AfterRemove = null;
                await meanwhile(sessionId).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A store that lets another request's work land right after the next save — the rotation writing the new id.</summary>
    private sealed class RotatingSessionStore : DelegatingSessionStore
    {
        public Func<UserSessionState, Task>? AfterNextSave { get; set; }

        public override async ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
        {
            await Inner.SaveAsync(session, cancellationToken).ConfigureAwait(false);

            if (AfterNextSave is { } meanwhile)
            {
                AfterNextSave = null;
                await meanwhile(session).ConfigureAwait(false);
            }
        }
    }
}
