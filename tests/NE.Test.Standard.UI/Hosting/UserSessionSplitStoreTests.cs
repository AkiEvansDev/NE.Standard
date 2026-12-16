using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Anonymous sessions stay in memory and signed-in ones go to the application's store: a session that signs in moves there, one an
/// update signs out moves back, and an anonymous one costs that store nothing.
/// </summary>
public sealed class UserSessionSplitStoreTests
{
    [Fact]
    public async Task AnAnonymousSessionNeverReachesTheSignedInStore()
    {
        CallCountingStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("visitor"), TestContext.Current.CancellationToken);

        Assert.True(await store.TouchAsync("visitor", DateTime.UtcNow, TestContext.Current.CancellationToken));
        Assert.True(await store.TryUpdateAsync("visitor", static session => session with { Language = "nl" }, TestContext.Current.CancellationToken));
        Assert.Equal("nl", (await store.TryGetAsync("visitor", TestContext.Current.CancellationToken))!.Language);

        await store.RemoveAsync("visitor", TestContext.Current.CancellationToken);

        Assert.Null(await store.TryGetAsync("visitor", TestContext.Current.CancellationToken));
        Assert.Equal(0, signedIn.Writes);
    }

    [Fact]
    public async Task ASessionThatSignsInMovesToTheSignedInStore()
    {
        CallCountingStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("visitor"), TestContext.Current.CancellationToken);

        Assert.True(await store.TryUpdateAsync("visitor", static session => session with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken));

        Assert.Equal(0, store.Anonymous.Count);
        Assert.Equal("ann", (await signedIn.TryGetAsync("visitor", TestContext.Current.CancellationToken))!.UserId);
        Assert.Equal("ann", (await store.TryGetAsync("visitor", TestContext.Current.CancellationToken))!.UserId);
        Assert.Equal(["visitor"], await store.FindByUserAsync("ann", TestContext.Current.CancellationToken));

        // Later changes go to the signed-in store.
        Assert.True(await store.TryUpdateAsync("visitor", static session => session with { Roles = FrozenSet.ToFrozenSet(["admin"], StringComparer.Ordinal) }, TestContext.Current.CancellationToken));
        Assert.Contains("admin", (await signedIn.TryGetAsync("visitor", TestContext.Current.CancellationToken))!.Roles);
    }

    [Fact]
    public async Task ASessionAnUpdateSignsOutMovesBackToMemory()
    {
        CallCountingStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken);

        Assert.Equal(0, store.Anonymous.Count);

        Assert.True(await store.TryUpdateAsync("member", static session => session with { IsAuthenticated = false, UserId = null }, TestContext.Current.CancellationToken));

        Assert.Null(await signedIn.TryGetAsync("member", TestContext.Current.CancellationToken));
        Assert.False((await store.TryGetAsync("member", TestContext.Current.CancellationToken))!.IsAuthenticated);
        Assert.Equal(1, store.Anonymous.Count);
        Assert.Empty(await store.FindByUserAsync("ann", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ASignOutRemovesTheSessionFromBothStores()
    {
        CallCountingStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken);
        await store.RemoveAsync("member", TestContext.Current.CancellationToken);

        Assert.Null(await store.TryGetAsync("member", TestContext.Current.CancellationToken));
        Assert.Null(await signedIn.TryGetAsync("member", TestContext.Current.CancellationToken));
        Assert.False(await store.TouchAsync("member", DateTime.UtcNow, TestContext.Current.CancellationToken));
    }

    /// <summary>A session ended between a sign-out's write and its move to memory stays ended (#111).</summary>
    [Fact]
    public async Task ASessionEndedWhileItSignsOutIsNotBroughtBack()
    {
        GatedUpdateStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken);

        Task<bool> signingOut = store.TryUpdateAsync("member", static session => session with { IsAuthenticated = false, UserId = null }, TestContext.Current.CancellationToken).AsTask();

        await signedIn.Updated.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await store.RemoveAsync("member", TestContext.Current.CancellationToken);

        signedIn.Release();
        _ = await signingOut.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Null(await store.TryGetAsync("member", TestContext.Current.CancellationToken));
        Assert.Equal(0, store.Anonymous.Count);
    }

    [Fact]
    public async Task AConcurrentSignInWhileASessionSignsOutKeepsTheSignedInSession()
    {
        GatedUpdateStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);

        await store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken);

        Task<bool> signingOut = store.TryUpdateAsync("member", static session => session with { IsAuthenticated = false, UserId = null }, TestContext.Current.CancellationToken).AsTask();

        await signedIn.Updated.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);
        Task savingSignedIn = store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "bob" }, TestContext.Current.CancellationToken).AsTask();

        signedIn.Release();
        _ = await signingOut.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);
        await savingSignedIn.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);

        UserSessionState? kept = await store.TryGetAsync("member", TestContext.Current.CancellationToken);
        Assert.NotNull(kept);
        Assert.True(kept.IsAuthenticated);
        Assert.Equal("bob", kept.UserId);
        Assert.Equal(0, store.Anonymous.Count);
        Assert.Equal("bob", (await signedIn.TryGetAsync("member", TestContext.Current.CancellationToken))!.UserId);

        GatedUpdateStore externalSignedIn = new();
        using UserSessionSplitStore externalStore = new(externalSignedIn);

        await externalStore.SaveAsync(Session("shared") with { IsAuthenticated = true, UserId = "ann" }, TestContext.Current.CancellationToken);

        Task<bool> externalSigningOut = externalStore.TryUpdateAsync("shared", static session => session with { IsAuthenticated = false, UserId = null }, TestContext.Current.CancellationToken).AsTask();

        await externalSignedIn.Updated.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);
        await externalSignedIn.SaveAsync(Session("shared") with { IsAuthenticated = true, UserId = "carol" }, TestContext.Current.CancellationToken);

        externalSignedIn.Release();
        _ = await externalSigningOut.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);

        Assert.Equal(0, externalStore.Anonymous.Count);
        Assert.Equal("carol", (await externalStore.TryGetAsync("shared", TestContext.Current.CancellationToken))!.UserId);
    }

    [Fact]
    public async Task ClonedRoleSetsAndConcurrentHeartbeatsStillAllowASignedOutSessionToMoveToMemory()
    {
        CloningHeartbeatStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);
        DateTime newerSeen = DateTime.UtcNow + TimeSpan.FromMinutes(2);

        await store.SaveAsync(
            Session("member") with
            {
                IsAuthenticated = true,
                UserId = "ann",
                Roles = FrozenSet.ToFrozenSet(["editor"], StringComparer.Ordinal),
                Permissions = FrozenSet.ToFrozenSet(["posts.write"], StringComparer.Ordinal)
            },
            TestContext.Current.CancellationToken
        );

        signedIn.HeartbeatOnNextRead = newerSeen;

        Assert.True(await store.TryUpdateAsync("member", static session => session with { IsAuthenticated = false, UserId = null }, TestContext.Current.CancellationToken));

        Assert.Null(await signedIn.TryGetAsync("member", TestContext.Current.CancellationToken));
        Assert.Equal(1, store.Anonymous.Count);

        UserSessionState? moved = await store.TryGetAsync("member", TestContext.Current.CancellationToken);
        Assert.NotNull(moved);
        Assert.False(moved.IsAuthenticated);
        Assert.Equal(newerSeen, moved.LastSeenAtUtc);
    }

    [Fact]
    public async Task TheCleanupSweepsBothStores()
    {
        CallCountingStore signedIn = new();
        using UserSessionSplitStore store = new(signedIn);
        DateTime old = DateTime.UtcNow - TimeSpan.FromDays(1);

        await store.SaveAsync(Session("visitor") with { LastSeenAtUtc = old }, TestContext.Current.CancellationToken);
        await store.SaveAsync(Session("member") with { IsAuthenticated = true, UserId = "ann", LastSeenAtUtc = old }, TestContext.Current.CancellationToken);
        await store.SaveAsync(Session("fresh"), TestContext.Current.CancellationToken);

        IReadOnlyList<string> removed = await store.CleanupAsync(DateTime.UtcNow, new UISessionOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(["visitor", "member"], removed);
        Assert.NotNull(await store.TryGetAsync("fresh", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TheRegistrationPutsTheApplicationsStoreBehindTheSplitStore()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IUserSessionStore, UserSessionMemoryStore>();
        _ = services.AddSignedInUserSessionStore<CallCountingStore>();

        using ServiceProvider provider = services.BuildServiceProvider();

        _ = Assert.IsType<UserSessionSplitStore>(provider.GetRequiredService<IUserSessionStore>());
        Assert.Same(provider.GetRequiredService<UserSessionSplitStore>(), provider.GetRequiredService<IUserSessionStore>());
        _ = provider.GetRequiredService<CallCountingStore>();
    }

    [Fact]
    public void TheRegistrationOfAWholeStoreReplacesTheDefault()
    {
        ServiceCollection services = new();
        _ = services.AddSingleton<IUserSessionStore, UserSessionMemoryStore>();
        _ = services.AddUserSessionStore<CallCountingStore>();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<CallCountingStore>(), provider.GetRequiredService<IUserSessionStore>());
    }

    private static UserSessionState Session(string sessionId)
        => new() { SessionId = sessionId, Language = "en", CreatedAtUtc = DateTime.UtcNow, LastSeenAtUtc = DateTime.UtcNow };

    /// <summary>A memory store whose update, once written, waits for the test before it answers.</summary>
    private sealed class GatedUpdateStore : DelegatingSessionStore
    {
        private readonly TaskCompletionSource _updated = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Updated => _updated.Task;

        public void Release()
            => _release.SetResult();

        public override async ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
        {
            var existed = await Inner.TryUpdateAsync(sessionId, update, cancellationToken).ConfigureAwait(false);

            _ = _updated.TrySetResult();
            await _release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            return existed;
        }
    }

    /// <summary>A memory store counting every call that could write.</summary>
    private sealed class CallCountingStore : DelegatingSessionStore
    {
        private int _writes;

        public int Writes => Volatile.Read(ref _writes);

        public override ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
        {
            _ = Interlocked.Increment(ref _writes);
            return Inner.SaveAsync(session, cancellationToken);
        }

        public override ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
        {
            _ = Interlocked.Increment(ref _writes);
            return Inner.TryUpdateAsync(sessionId, update, cancellationToken);
        }

        public override ValueTask<bool> TouchAsync(string sessionId, DateTime utcNow, CancellationToken cancellationToken = default)
        {
            _ = Interlocked.Increment(ref _writes);
            return Inner.TouchAsync(sessionId, utcNow, cancellationToken);
        }

        public override ValueTask RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            _ = Interlocked.Increment(ref _writes);
            return Inner.RemoveAsync(sessionId, cancellationToken);
        }
    }

    /// <summary>Simulates a persistent store that deserializes fresh role/permission set instances and records a concurrent heartbeat on read.</summary>
    private sealed class CloningHeartbeatStore : DelegatingSessionStore
    {
        public DateTime? HeartbeatOnNextRead { get; set; }

        public override async ValueTask<UserSessionState?> TryGetAsync(string sessionId, CancellationToken cancellationToken = default)
        {
            UserSessionState? current = await Inner.TryGetAsync(sessionId, cancellationToken).ConfigureAwait(false);

            if (current is null)
                return null;

            if (HeartbeatOnNextRead is DateTime touched)
            {
                HeartbeatOnNextRead = null;
                _ = await Inner.TouchAsync(sessionId, touched, cancellationToken).ConfigureAwait(false);
                current = current with { LastSeenAtUtc = touched };
            }

            return current with
            {
                Roles = FrozenSet.ToFrozenSet(current.Roles, StringComparer.Ordinal),
                Permissions = FrozenSet.ToFrozenSet(current.Permissions, StringComparer.Ordinal)
            };
        }
    }
}
