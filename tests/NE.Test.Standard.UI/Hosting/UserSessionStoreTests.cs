using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Files;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

public sealed class UserSessionStoreTests
{
    [Fact]
    public async Task StoreShouldRoundTripASession()
    {
        UserSessionMemoryStore store = new();
        UserSessionState session = CreateSession("abc", DateTime.UtcNow);

        await store.SaveAsync(session, TestContext.Current.CancellationToken);

        UserSessionState? loaded = await store.TryGetAsync("abc", TestContext.Current.CancellationToken);

        Assert.NotNull(loaded);
        Assert.Equal("abc", loaded.SessionId);

        await store.RemoveAsync("abc", TestContext.Current.CancellationToken);

        Assert.Null(await store.TryGetAsync("abc", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StoreShouldRemoveOnlyIdleSessions()
    {
        UserSessionMemoryStore store = new();
        DateTime now = DateTime.UtcNow;

        await store.SaveAsync(CreateSession("fresh", now), TestContext.Current.CancellationToken);
        await store.SaveAsync(CreateSession("idle", now - TimeSpan.FromHours(3)), TestContext.Current.CancellationToken);

        IReadOnlyList<string> removed = await store.CleanupAsync(now, new UISessionOptions { IdleTimeout = TimeSpan.FromHours(1) }, TestContext.Current.CancellationToken);

        Assert.Equal(["idle"], removed);
        Assert.NotNull(await store.TryGetAsync("fresh", TestContext.Current.CancellationToken));
        Assert.Null(await store.TryGetAsync("idle", TestContext.Current.CancellationToken));
    }

    /// <summary>What a crawler leaves — a session no client used — goes on the short timeout; a used one keeps the long one.</summary>
    [Fact]
    public async Task UnclaimedSessionGoesOnItsShortTimeout()
    {
        UserSessionMemoryStore store = new();
        DateTime now = DateTime.UtcNow;
        DateTime tenMinutesAgo = now - TimeSpan.FromMinutes(10);

        await store.SaveAsync(CreateSession("claimed", tenMinutesAgo), TestContext.Current.CancellationToken);
        await store.SaveAsync(CreateSession("unclaimed", tenMinutesAgo) with { IsUnclaimed = true }, TestContext.Current.CancellationToken);

        IReadOnlyList<string> removed = await store.CleanupAsync(now, new UISessionOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(["unclaimed"], removed);
        Assert.NotNull(await store.TryGetAsync("claimed", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolverTreatsAnUnclaimedSessionPastItsTimeoutAsAbsent()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver();

        await store.SaveAsync(CreateSession("crawled", DateTime.UtcNow - TimeSpan.FromMinutes(10)) with { IsUnclaimed = true }, TestContext.Current.CancellationToken);

        IUserSessionContext resolved = await resolver.ResolveAsync(InitData("crawled"), TestContext.Current.CancellationToken);

        Assert.NotEqual("crawled", resolved.SessionId);
    }

    /// <summary>
    /// Past <see cref="UISessionOptions.MaxUnclaimedSessions"/> a render gives up the oldest session no tab claimed; one a tab attached
    /// to is never counted, so it stays however many loads follow.
    /// </summary>
    [Fact]
    public async Task RendersPastTheUnclaimedLimitGiveUpTheOldestUnclaimedSession()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureServices: static services => services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>(), configureApplication: static application => _ = application.ConfigureSessions(static sessions => sessions.MaxUnclaimedSessions = 2));
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        var claimed = await RenderAsync(testHost, sessionId: null);
        _ = await RenderAsync(testHost, claimed, UIViewRequestPhase.Attach);

        var oldest = await RenderAsync(testHost, sessionId: null);
        var second = await RenderAsync(testHost, sessionId: null);
        var third = await RenderAsync(testHost, sessionId: null);

        Assert.Null(await store.TryGetAsync(oldest, TestContext.Current.CancellationToken));
        Assert.NotNull(await store.TryGetAsync(second, TestContext.Current.CancellationToken));
        Assert.NotNull(await store.TryGetAsync(third, TestContext.Current.CancellationToken));
        Assert.False((await RequireSessionAsync(store, claimed)).IsUnclaimed);
    }

    private static async Task<string> RenderAsync(UITestHost testHost, string? sessionId, UIViewRequestPhase phase = UIViewRequestPhase.Open)
    {
        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", Credential = UITestSessionResolver.AnonymousCredential },
            phase,
            TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

        return resolution.Session.SessionId;
    }

    /// <summary>A page render still issues and stores an anonymous session; the tab attaching is what claims it, under the same id.</summary>
    [Fact]
    public async Task RenderedSessionStaysUnclaimedUntilItsTabAttaches()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution rendered = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab", Credential = UITestSessionResolver.AnonymousCredential },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        var sessionId = rendered.Session.SessionId;

        Assert.True((await RequireSessionAsync(store, sessionId)).IsUnclaimed);

        UIViewResolution reloaded = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", Credential = UITestSessionResolver.AnonymousCredential },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.True((await RequireSessionAsync(store, sessionId)).IsUnclaimed);

        UIViewResolution attached = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab", Credential = UITestSessionResolver.AnonymousCredential },
            UIViewRequestPhase.Attach,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(sessionId, reloaded.Session.SessionId);
        Assert.Equal(sessionId, attached.Session.SessionId);
        Assert.False((await RequireSessionAsync(store, sessionId)).IsUnclaimed);
    }

    [Fact]
    public async Task WritingIntoASessionClaimsIt()
    {
        UserSessionMemoryStore store = new();

        await store.SaveAsync(CreateSession("rendered", DateTime.UtcNow) with { IsUnclaimed = true }, TestContext.Current.CancellationToken);

        _ = await store.SetThemeModeAsync("rendered", UIThemeMode.Dark, TestContext.Current.CancellationToken);

        Assert.False((await RequireSessionAsync(store, "rendered")).IsUnclaimed);
    }

    /// <summary>A theme is written onto what the store holds at the write, so a role revoked meanwhile stays revoked.</summary>
    [Fact]
    public async Task ThemeIsWrittenOntoTheSessionAsStoredNotAsRead()
    {
        RevokingSessionStore store = new();

        await store.SaveAsync(CreateSession("themed", DateTime.UtcNow) with { IsAuthenticated = true, Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal) }, TestContext.Current.CancellationToken);

        store.BeforeNextUpdate = static session => session with { Roles = FrozenSet<string>.Empty };

        UserSessionState? written = await store.SetThemeModeAsync("themed", UIThemeMode.Dark, TestContext.Current.CancellationToken);

        UserSessionState stored = await RequireSessionAsync(store, "themed");

        Assert.Equal(stored, written);
        Assert.Equal(UIThemeMode.Dark, stored.ThemeMode);
        Assert.Empty(stored.Roles);
        Assert.Equal(stored, await store.SetThemeModeAsync("themed", UIThemeMode.Dark, TestContext.Current.CancellationToken));
        Assert.Null(await store.SetThemeModeAsync("gone", UIThemeMode.Dark, TestContext.Current.CancellationToken));
    }

    /// <summary>A language the session already holds leaves it as stored, as an unchanged theme does.</summary>
    [Fact]
    public async Task TheSameLanguageLeavesTheSessionAsStored()
    {
        UserSessionMemoryStore store = new();

        await store.SaveAsync(CreateSession("spoken", DateTime.UtcNow) with { Language = "zh-Hans" }, TestContext.Current.CancellationToken);

        UserSessionState before = await RequireSessionAsync(store, "spoken");
        UserSessionState? answer = await store.SetLanguageAsync("spoken", "zh-Hans", TestContext.Current.CancellationToken);

        Assert.Same(before, answer);
        Assert.Equal("en", (await store.SetLanguageAsync("spoken", "en", TestContext.Current.CancellationToken))?.Language);
        Assert.Null(await store.SetLanguageAsync("gone", "en", TestContext.Current.CancellationToken));
    }

    /// <summary>An expired session's uploads are reachable through nothing else, so the sweep that removes it removes them.</summary>
    [Fact]
    public async Task SessionCleanupRemovesTheSessionsFiles()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.ConfigureSessions(static sessions => sessions.CleanupInterval = TimeSpan.FromMilliseconds(50)));
        IUserSessionStore sessions = testHost.Services.GetRequiredService<IUserSessionStore>();
        IUIFileStore files = testHost.Services.GetRequiredService<IUIFileStore>();
        DateTime now = DateTime.UtcNow;

        // Files first: a sweep between an expired session's save and its upload would take the session and leave the upload behind.
        await SaveUploadAsync(files, "expired");
        await SaveUploadAsync(files, "live");
        await sessions.SaveAsync(CreateSession("expired", now - TimeSpan.FromHours(3)), TestContext.Current.CancellationToken);
        await sessions.SaveAsync(CreateSession("live", now), TestContext.Current.CancellationToken);

        // Polled: the sweep runs on the host's own schedule.
        for (var attempt = 0; attempt < 100 && await files.GetUploadedBytesAsync("expired", TestContext.Current.CancellationToken) != 0; attempt++)
            await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(0, await files.GetUploadedBytesAsync("expired", TestContext.Current.CancellationToken));
        Assert.Equal(3 + UIAllowanceCharge.Overhead("file.bin"), await files.GetUploadedBytesAsync("live", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SignOutRemovesTheSessionsFiles()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        IUIFileStore files = testHost.Services.GetRequiredService<IUIFileStore>();
        IUserSessionStore sessions = testHost.Services.GetRequiredService<IUserSessionStore>();
        var sessionId = resolution.Handle.Session.SessionId;

        await SaveUploadAsync(files, sessionId);

        await Assert.IsAssignableFrom<IUIContextController>(resolution.Runtime!.Controller).Context.SignOutAsync(TestContext.Current.CancellationToken);

        Assert.Null(await sessions.TryGetAsync(sessionId, TestContext.Current.CancellationToken));
        Assert.Equal(0, await files.GetUploadedBytesAsync(sessionId, TestContext.Current.CancellationToken));
    }

    private static async Task SaveUploadAsync(IUIFileStore files, string sessionId)
    {
        using MemoryStream content = new([1, 2, 3]);

        _ = await files.SaveUploadAsync(sessionId, "selection", "file.bin", "application/octet-stream", content, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    [Fact]
    public async Task ResolverShouldIssueANewSessionWhenNonePresented()
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver();

        IUserSessionContext session = await resolver.ResolveAsync(InitData(sessionId: null), TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(session.SessionId));
    }

    [Fact]
    public async Task ResolverShouldReturnThePresentedSession()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver();

        await store.SaveAsync(CreateSession("known", DateTime.UtcNow), TestContext.Current.CancellationToken);

        IUserSessionContext resolved = await resolver.ResolveAsync(InitData("known"), TestContext.Current.CancellationToken);

        Assert.Equal("known", resolved.SessionId);
    }

    [Fact]
    public async Task ResolverShouldCarryIdentityAcrossRequests()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver();

        UserSessionState signedIn = CreateSession("known", DateTime.UtcNow) with
        {
            IsAuthenticated = true,
            Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal)
        };

        await store.SaveAsync(signedIn, TestContext.Current.CancellationToken);

        IUserSessionContext resolved = await resolver.ResolveAsync(InitData("known"), TestContext.Current.CancellationToken);

        Assert.True(resolved.IsAuthenticated);
        Assert.Contains("admin", resolved.Roles);
    }

    /// <summary>Persisting is the host's job, so the store holds the current session whichever resolver is installed.</summary>
    [Fact]
    public async Task HostShouldPersistTheResolvedSession()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        UserSessionState? stored = await store.TryGetAsync(resolution.Session.SessionId, TestContext.Current.CancellationToken);

        Assert.NotNull(stored);
        Assert.Equal(resolution.Session.SessionId, stored.SessionId);
    }

    /// <summary>
    /// A tab that only sends hub traffic — never reloading the page — must still keep its session alive: the idle
    /// timeout is refreshed from a command once the throttle window (a tenth of it) has passed.
    /// </summary>
    [Fact]
    public async Task HubActivityRefreshesLastSeenAfterTheThrottleInterval()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(application => application.ConfigureSessions(options => options.IdleTimeout = TimeSpan.FromSeconds(1)));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        CompiledUIEvent setTitle = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand));

        UserSessionState afterAttach = await RequireSessionAsync(store, resolution.Handle.Session.SessionId);

        await Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);
        _ = await InvokeSetTitleAsync(testHost, resolution, setTitle);

        UserSessionState afterFirstCall = await RequireSessionAsync(store, resolution.Handle.Session.SessionId);
        Assert.True(afterFirstCall.LastSeenAtUtc > afterAttach.LastSeenAtUtc);

        await Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);
        _ = await InvokeSetTitleAsync(testHost, resolution, setTitle);

        UserSessionState afterSecondCall = await RequireSessionAsync(store, resolution.Handle.Session.SessionId);
        Assert.True(afterSecondCall.LastSeenAtUtc > afterFirstCall.LastSeenAtUtc);
    }

    /// <summary>
    /// Two calls inside the throttle window persist once, not once per message. The idle timeout is long, so the window is the touch
    /// resolution's minute rather than a tenth of the timeout, which a slow machine could outlast between the two.
    /// </summary>
    [Fact]
    public async Task HubActivityWithinTheThrottleIntervalPersistsOnce()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost(application => application.ConfigureSessions(options => options.IdleTimeout = TimeSpan.FromHours(1)));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        CompiledUIEvent setTitle = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromCommand));

        _ = await InvokeSetTitleAsync(testHost, resolution, setTitle);

        UserSessionState afterFirstCall = await RequireSessionAsync(store, resolution.Handle.Session.SessionId);

        _ = await InvokeSetTitleAsync(testHost, resolution, setTitle);

        UserSessionState afterSecondCall = await RequireSessionAsync(store, resolution.Handle.Session.SessionId);
        Assert.Equal(afterFirstCall.LastSeenAtUtc, afterSecondCall.LastSeenAtUtc);
    }

    private static async Task<UserSessionState> RequireSessionAsync(IUserSessionStore store, string sessionId)
    {
        UserSessionState? session = await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.NotNull(session);
        return session;
    }

    private static Task<UICommandExecutionResult> InvokeSetTitleAsync(UITestHost testHost, RuntimeResolution resolution, CompiledUIEvent setTitle)
        => testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = setTitle.Id,
                DynamicParameters = []
            },
            TestContext.Current.CancellationToken
        );

    /// <summary>Session fixation: the shell render is the only half of a page load that can write the new cookie.</summary>
    [Fact]
    public async Task OpenShouldReplaceTheSessionIdAfterSignIn()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution first = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        var plantedId = first.Session.SessionId;

        await store.SaveAsync(
            (await store.TryGetAsync(plantedId, TestContext.Current.CancellationToken))! with { IsAuthenticated = true, PendingIdRotation = true },
            TestContext.Current.CancellationToken
        );

        UIViewResolution second = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = plantedId, ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.NotEqual(plantedId, second.Session.SessionId);
        Assert.True(second.Session.IsAuthenticated);

        Assert.Null(await store.TryGetAsync(plantedId, TestContext.Current.CancellationToken));

        UserSessionState? rotated = await store.TryGetAsync(second.Session.SessionId, TestContext.Current.CancellationToken);

        Assert.NotNull(rotated);
        Assert.False(rotated.PendingIdRotation);
    }

    /// <summary>A file picked before signing in is still the reader's after the id is replaced.</summary>
    [Fact]
    public async Task OpenShouldMoveTheSessionsFilesToTheReplacedId()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();
        IUIFileStore files = testHost.Services.GetRequiredService<IUIFileStore>();

        UIViewResolution first = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        var plantedId = first.Session.SessionId;

        using MemoryStream content = new([1, 2, 3]);
        UIUploadFile upload = await files.SaveUploadAsync(plantedId, "selection", "avatar.png", "image/png", content, TestContext.Current.CancellationToken);

        await store.SaveAsync(
            (await store.TryGetAsync(plantedId, TestContext.Current.CancellationToken))! with { IsAuthenticated = true, PendingIdRotation = true },
            TestContext.Current.CancellationToken
        );

        UIViewResolution second = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = plantedId, ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

        Assert.Null(await files.GetUploadAsync(plantedId, upload.FileId, TestContext.Current.CancellationToken));
        Assert.NotNull(await files.GetUploadAsync(second.Session.SessionId, upload.FileId, TestContext.Current.CancellationToken));
    }

    /// <summary>An attach cannot write the cookie, so the flag has to survive until a shell render can act on it.</summary>
    [Fact]
    public async Task AttachShouldKeepTheSessionIdAndThePendingFlag()
    {
        using UITestHost testHost = UITestHostFactory.Create();
        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        UIViewResolution first = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Attach,
            TestContext.Current.CancellationToken
        );

        var sessionId = first.Session.SessionId;

        await store.SaveAsync(
            (await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken))! with { IsAuthenticated = true, PendingIdRotation = true },
            TestContext.Current.CancellationToken
        );

        UIViewResolution attached = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab" },
            UIViewRequestPhase.Attach,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(sessionId, attached.Session.SessionId);

        UserSessionState? stored = await store.TryGetAsync(sessionId, TestContext.Current.CancellationToken);

        Assert.NotNull(stored);
        Assert.True(stored.PendingIdRotation);
    }

    [Fact]
    public async Task ResolverShouldIssueANewSessionWhenThePresentedOneExpired()
    {
        (StoredUserSessionResolver resolver, UserSessionMemoryStore store) = CreateResolver(TimeSpan.FromMinutes(30));

        await store.SaveAsync(CreateSession("stale", DateTime.UtcNow - TimeSpan.FromHours(2)), TestContext.Current.CancellationToken);

        IUserSessionContext session = await resolver.ResolveAsync(InitData("stale"), TestContext.Current.CancellationToken);

        Assert.NotEqual("stale", session.SessionId);
    }

    [Fact]
    public async Task ResolverShouldIssueANewSessionWhenThePresentedOneIsUnknown()
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver();

        IUserSessionContext session = await resolver.ResolveAsync(InitData("never-issued"), TestContext.Current.CancellationToken);

        Assert.NotEqual("never-issued", session.SessionId);
    }

    /// <summary>A credential-derived id is not unique per visitor, and the session id is part of the runtime key.</summary>
    [Fact]
    public async Task ResolverShouldNotDeriveTheSessionIdFromTheCredential()
    {
        (StoredUserSessionResolver resolver, _) = CreateResolver();

        IUserSessionContext first = await resolver.ResolveAsync(
            new UserSessionInitData { ConnectionId = "c1", ClientWindowId = "t1", Credential = "authenticated" },
            TestContext.Current.CancellationToken
        );

        IUserSessionContext second = await resolver.ResolveAsync(
            new UserSessionInitData { ConnectionId = "c2", ClientWindowId = "t2", Credential = "authenticated" },
            TestContext.Current.CancellationToken
        );

        Assert.NotEqual(first.SessionId, second.SessionId);
    }

    private static (StoredUserSessionResolver Resolver, UserSessionMemoryStore Store) CreateResolver(TimeSpan? idleTimeout = null)
    {
        ServiceCollection services = new();
        using ServiceProvider provider = services.BuildServiceProvider();

        UIApplicationBuilder builder = new();

        if (idleTimeout is TimeSpan timeout)
            _ = builder.ConfigureSessions(options => options.IdleTimeout = timeout);

        UIApplication application = builder.Build(provider);
        UserSessionMemoryStore store = new();

        return (new StoredUserSessionResolver(store, application, new StandardUserClaimsMapper(application)), store);
    }

    private static UserSessionInitData InitData(string? sessionId)
        => new() { SessionId = sessionId, ConnectionId = "connection", ClientWindowId = "tab" };

    /// <summary>A touch or an update reaches only a session that is there: writing one back would undo a sign-out made meanwhile.</summary>
    [Fact]
    public async Task TouchAndUpdateNeverCreateASession()
    {
        UserSessionMemoryStore store = new();
        DateTime now = DateTime.UtcNow;

        Assert.False(await store.TouchAsync("gone", now, TestContext.Current.CancellationToken));
        Assert.False(await store.TryUpdateAsync("gone", static session => session with { IsAuthenticated = true }, TestContext.Current.CancellationToken));
        Assert.Null(await store.TryGetAsync("gone", TestContext.Current.CancellationToken));

        await store.SaveAsync(CreateSession("known", now - TimeSpan.FromHours(1)) with { UserId = "ann" }, TestContext.Current.CancellationToken);

        Assert.True(await store.TouchAsync("known", now, TestContext.Current.CancellationToken));

        UserSessionState? touched = await store.TryGetAsync("known", TestContext.Current.CancellationToken);

        Assert.Equal(now, touched!.LastSeenAtUtc);
        Assert.Equal("ann", touched.UserId);
    }

    /// <summary>
    /// A request that read a signed-in session just before another signed it out must not write it back: under the session
    /// identity source the identity lives only in the store, so the request goes on as a new anonymous session.
    /// </summary>
    [Fact]
    public async Task HostDoesNotBringBackASessionRemovedWhileItWasResolved()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureServices: static services => services.AddSingleton<IUserSessionResolver>(new StaleSignedInResolver()));

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = "signed-out", ConnectionId = "connection", ClientWindowId = "tab" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        IUserSessionStore store = testHost.Services.GetRequiredService<IUserSessionStore>();

        Assert.False(resolution.Session.IsAuthenticated);
        Assert.NotEqual("signed-out", resolution.Session.SessionId);
        Assert.Null(await store.TryGetAsync("signed-out", TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A role revoked and a language picked between the stock resolver's read and the host's write stand: the write takes the
    /// store's word for what the resolver only echoed.
    /// </summary>
    [Fact]
    public async Task HostDoesNotWriteBackARoleRevokedWhileItWasResolved()
    {
        RevokingSessionStore store = new();

        using UITestHost testHost = UITestHostFactory.Create(configureServices: services =>
        {
            _ = services.AddSingleton<IUserSessionStore>(store);
            _ = services.AddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
        });

        await store.SaveAsync(CreateSession("signed-in", DateTime.UtcNow) with { IsAuthenticated = true, UserId = "ann", Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal) }, TestContext.Current.CancellationToken);

        store.BeforeNextUpdate = static stored => stored with { Language = "fr", Roles = FrozenSet<string>.Empty };

        UIViewResolution resolution = await testHost.Host.ResolveViewAsync(
            new UINavigationRequest { Route = "/static" },
            new UserSessionInitData { SessionId = "signed-in", ConnectionId = "connection", ClientWindowId = "tab" },
            cancellationToken: TestContext.Current.CancellationToken
        );

        UserSessionState stored = await RequireSessionAsync(store, "signed-in");

        Assert.Empty(stored.Roles);
        Assert.Equal("fr", stored.Language);
        Assert.True(stored.IsAuthenticated);
        Assert.Empty(resolution.Session.Roles);
        Assert.Equal("fr", resolution.Session.Language);
    }

    /// <summary>A store that lets one change of another request's land just before the next update reads the session.</summary>
    private sealed class RevokingSessionStore : DelegatingSessionStore
    {
        public Func<UserSessionState, UserSessionState>? BeforeNextUpdate { get; set; }

        public override async ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
        {
            if (BeforeNextUpdate is { } meanwhile)
            {
                BeforeNextUpdate = null;
                _ = await Inner.TryUpdateAsync(sessionId, meanwhile, cancellationToken).ConfigureAwait(false);
            }

            return await Inner.TryUpdateAsync(sessionId, update, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Answers the signed-in session it read before the store let it go.</summary>
    private sealed class StaleSignedInResolver : IUserSessionResolver
    {
        public Task<IUserSessionContext> ResolveAsync(UserSessionInitData initData, CancellationToken cancellationToken = default)
            => Task.FromResult<IUserSessionContext>(UserSessionContext.Authenticated(initData.SessionId!, userId: "ann"));
    }

    private static UserSessionState CreateSession(string sessionId, DateTime lastSeenAtUtc)
        => new()
        {
            SessionId = sessionId,
            Language = "en",
            CreatedAtUtc = lastSeenAtUtc,
            LastSeenAtUtc = lastSeenAtUtc
        };
}
