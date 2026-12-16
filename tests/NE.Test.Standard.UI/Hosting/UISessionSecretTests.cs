using System;
using System.Collections.Frozen;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// The client carries a secret and the framework knows the session by SHA-256 of it: the store, the runtimes and a controller
/// only ever see the id, and the secret goes out once — to the load that issued it.
/// </summary>
public sealed class UISessionSecretTests
{
    [Fact]
    public void ASecretOpensOneIdThatIsNotItself()
    {
        UISessionSecret secret = UISessionSecret.New();

        Assert.Equal(secret.SessionId, UISessionSecret.ToSessionId(secret.Value));
        Assert.NotEqual(secret.Value, secret.SessionId);
        Assert.Matches("^[0-9a-f]{64}$", secret.SessionId);
        Assert.NotEqual(secret.Value, UISessionSecret.New().Value);
    }

    [Fact]
    public void AKeyNoSecretCouldBeOpensNothing()
    {
        Assert.Null(UISessionSecret.TryToSessionId(null));
        Assert.Null(UISessionSecret.TryToSessionId(" "));
        Assert.Null(UISessionSecret.TryToSessionId(new string('a', 129)));
        Assert.NotNull(UISessionSecret.TryToSessionId("planted"));
    }

    /// <summary>A new session is stored under the id its secret opens, and the resolution hands the secret out for the client.</summary>
    [Fact]
    public async Task ANewSessionIsStoredUnderTheIdItsIssuedSecretOpens()
    {
        using UITestHost testHost = CreateHost(new UserSessionMemoryStore());
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution opened = await OpenAsync(testHost, sessionId: null);

        Assert.NotNull(opened.IssuedSecret);
        Assert.Equal(UISessionSecret.ToSessionId(opened.IssuedSecret.Value), opened.Session.SessionId);
        Assert.NotNull(await store.TryGetAsync(opened.Session.SessionId, TestContext.Current.CancellationToken));
        Assert.Null(await store.TryGetAsync(opened.IssuedSecret.Value, TestContext.Current.CancellationToken));

        UIViewResolution again = await OpenAsync(testHost, opened.Session.SessionId);

        Assert.Equal(opened.Session.SessionId, again.Session.SessionId);
        Assert.Null(again.IssuedSecret);
    }

    /// <summary>A resolver built on the base class takes the id the request issues, so its new sessions reach a client too.</summary>
    [Fact]
    public async Task AResolverOnTheBaseClassIssuesTheIdItTakes()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureServices: static services => services.AddSingleton<IUserSessionResolver>(new BaseClassResolver()));

        UIViewResolution opened = await OpenAsync(testHost, sessionId: null);

        Assert.NotNull(opened.IssuedSecret);
        Assert.Equal(opened.IssuedSecret.SessionId, opened.Session.SessionId);
    }

    /// <summary>
    /// A resolver on the base class takes the id it is offered, but one the store does not hold is never planted: a load goes on under
    /// a new secret, and an attach stores nothing and answers none.
    /// </summary>
    [Fact]
    public async Task AResolverOnTheBaseClassPlantsNoPresentedId()
    {
        const string plantedId = "planted";

        using UITestHost testHost = UITestHostFactory.Create(configureServices: static services => services.AddSingleton<IUserSessionResolver>(new BaseClassResolver()));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution? attached = await testHost.Host.ResolvePresentedViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = plantedId, ConnectionId = "connection", ClientWindowId = "tab" },
            TestContext.Current.CancellationToken
        );

        Assert.Null(attached);
        Assert.Null(await store.TryGetAsync(plantedId, TestContext.Current.CancellationToken));

        UIViewResolution opened = await OpenAsync(testHost, plantedId);

        Assert.NotNull(opened.IssuedSecret);
        Assert.Equal(opened.IssuedSecret.SessionId, opened.Session.SessionId);
        Assert.Null(await store.TryGetAsync(plantedId, TestContext.Current.CancellationToken));
        Assert.NotNull(await store.TryGetAsync(opened.Session.SessionId, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A sign-in's rotation issues a new secret; a load of the old id overlapping it keeps that id and is handed no secret — the
    /// fixation defence.
    /// </summary>
    [Fact]
    public async Task TheRotationIssuesANewSecretAndAnOverlappingLoadNone()
    {
        const string plantedId = "planted";
        SaveHookStore store = new();
        DateTime utcNow = DateTime.UtcNow;

        await store.SaveAsync(new UserSessionState
        {
            SessionId = plantedId,
            Language = "en",
            IsAuthenticated = true,
            UserId = "ann",
            Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal),
            PendingIdRotation = true,
            CreatedAtUtc = utcNow,
            LastSeenAtUtc = utcNow
        }, TestContext.Current.CancellationToken);

        using UITestHost testHost = CreateHost(store);
        UIViewResolution? loser = null;

        // The rotation's first save writes the new id; a load of the old one arriving then finds the rotation claimed.
        store.AfterNextSave = async () => loser = await OpenAsync(testHost, plantedId).ConfigureAwait(false);

        UIViewResolution winner = await OpenAsync(testHost, plantedId);

        Assert.NotNull(winner.IssuedSecret);
        Assert.Equal(winner.IssuedSecret.SessionId, winner.Session.SessionId);
        Assert.NotEqual(plantedId, winner.Session.SessionId);

        Assert.NotNull(loser);
        Assert.Equal(plantedId, loser.Session.SessionId);
        Assert.Null(loser.IssuedSecret);
    }

    /// <summary>
    /// Another client presenting the old id once a sign-in moved it — a key a sibling subdomain planted — is a new anonymous session:
    /// it is handed a secret of its own, never the signed-in one.
    /// </summary>
    [Fact]
    public async Task ALoadOfTheOldIdAfterASignInGetsNoAuthenticatedSecret()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UISignInTestView, UISignInTestController>("/sign-in", static route => route.AllowAnonymous()));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution planted = await OpenAsync(testHost, sessionId: null, "/sign-in");
        UIViewResolution attached = await testHost.Host.ResolveViewAsync(new UINavigationRequest { Route = "/sign-in" }, new UserSessionInitData { SessionId = planted.Session.SessionId, ConnectionId = "victim", ClientWindowId = "tab" }, UIViewRequestPhase.Attach, TestContext.Current.CancellationToken);
        RuntimeResolution page = await testHost.Host.AttachRuntimeAsync(attached, "tab", TestContext.Current.CancellationToken);
        CompiledUIEvent signIn = UITestHostFactory.GetEvent(page.Runtime!.View, nameof(UISignInTestController.SignIn));

        _ = await testHost.Host.ProcessEventAsync(page.Handle, new UICommandRequest { EventId = signIn.Id }, TestContext.Current.CancellationToken);

        var signedInId = page.Handle.Session.SessionId;
        UIViewResolution other = await OpenAsync(testHost, planted.Session.SessionId, "/sign-in");

        Assert.NotEqual(planted.Session.SessionId, signedInId);
        Assert.False(other.Session.IsAuthenticated);
        Assert.NotNull(other.IssuedSecret);
        Assert.Equal(other.IssuedSecret.SessionId, other.Session.SessionId);
        Assert.NotEqual(signedInId, other.Session.SessionId);
        Assert.NotEqual(planted.Session.SessionId, other.Session.SessionId);
        Assert.True((await store.TryGetAsync(signedInId, TestContext.Current.CancellationToken))?.IsAuthenticated);
    }

    private static UITestHost CreateHost(IUserSessionStore store)
        => UITestHostFactory.Create(configureServices: services =>
        {
            _ = services.AddSingleton(store);
            _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
        });

    private static Task<UIViewResolution> OpenAsync(UITestHost testHost, string? sessionId, string route = "/static")
        => testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = route },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

    private sealed class BaseClassResolver : UserSessionResolverBase
    {
        protected override Task<UserSessionContext> ResolveCoreAsync(UserSessionInitData initData, CancellationToken cancellationToken)
            => Task.FromResult(Anonymous(initData));
    }

    /// <summary>A memory store that lets another request land right after its next save.</summary>
    private sealed class SaveHookStore : DelegatingSessionStore
    {
        public Func<Task>? AfterNextSave { get; set; }

        public override async ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
        {
            await Inner.SaveAsync(session, cancellationToken).ConfigureAwait(false);

            if (AfterNextSave is { } meanwhile)
            {
                AfterNextSave = null;
                await meanwhile().ConfigureAwait(false);
            }
        }
    }
}
