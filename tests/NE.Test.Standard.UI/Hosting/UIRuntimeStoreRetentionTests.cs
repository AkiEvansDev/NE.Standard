using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// What the runtime store keeps and for how long: a runtime the page render built and no client ever presented is kept for its
/// own short window, not for the one a disconnected client's runtime earns, and a session holds no more runtimes than its cap.
/// </summary>
public class UIRuntimeStoreRetentionTests
{
    private static readonly TimeSpan Disconnected = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Unclaimed = TimeSpan.FromSeconds(30);
    private static readonly UIFlushOptions Flush = new(TimeSpan.FromMinutes(1));

    [Fact]
    public async Task UnclaimedRenderRuntimeGoesOnTheShortRetention()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = Attach(store, Key("page-1"), "page-1", start);
        _ = store.Detach("page-1", start, out _, out _);

        Assert.Equal(0, await store.CleanupAsync(start + TimeSpan.FromSeconds(29), Disconnected, Unclaimed));
        Assert.Equal(1, await store.CleanupAsync(start + TimeSpan.FromSeconds(31), Disconnected, Unclaimed));
    }

    [Fact]
    public async Task AdoptedRuntimeKeepsTheDisconnectedRetention()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry entry = Attach(store, Key("tab-1"), "connection-1", start);
        entry.MarkAdopted();
        _ = store.Detach("connection-1", start, out _, out _);

        Assert.Equal(0, await store.CleanupAsync(start + TimeSpan.FromMinutes(9), Disconnected, Unclaimed));
        Assert.Equal(1, await store.CleanupAsync(start + TimeSpan.FromMinutes(11), Disconnected, Unclaimed));
    }

    [Fact]
    public async Task AttachedRuntimeIsNeverSweptHoweverLongItSits()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = Attach(store, Key("tab-1"), "connection-1", start);

        Assert.Equal(0, await store.CleanupAsync(start + TimeSpan.FromHours(4), Disconnected, Unclaimed));
    }

    /// <summary>A background command must not have its runtime disposed under it by a cleanup pass racing the disconnect.</summary>
    [Fact]
    public async Task RuntimeWithACommandInFlightIsKeptPastRetentionUntilItCompletes()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry entry = Attach(store, Key("tab-1"), "connection-1", start);
        entry.MarkAdopted();

        StubRuntime runtime = (StubRuntime)entry.Runtime;
        runtime.HasCommandsInFlight = true;

        _ = store.Detach("connection-1", start, out _, out _);

        Assert.Equal(0, await store.CleanupAsync(start + TimeSpan.FromMinutes(11), Disconnected, Unclaimed));

        runtime.HasCommandsInFlight = false;

        Assert.Equal(1, await store.CleanupAsync(start + TimeSpan.FromMinutes(11), Disconnected, Unclaimed));
    }

    [Fact]
    public void SessionAtItsCapGivesUpItsIdlestDisconnectedRuntime()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry oldest = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 2);
        _ = Attach(store, Key("tab-2"), "connection-2", start + TimeSpan.FromMinutes(1), maxPerSession: 2);
        _ = store.Detach("connection-1", start + TimeSpan.FromMinutes(2), out _, out _);

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-3"), "connection-3", static () => new StubRuntime(), start + TimeSpan.FromMinutes(3), Flush, MaxPerSession: 2, MaxUnclaimedPerSession: 2));

        Assert.True(acquired.Created);
        Assert.Same(oldest.Runtime, acquired.Evicted);
        Assert.False(store.TryGet(Key("tab-1"), out _));

        acquired.Evicted?.Dispose();
    }

    [Fact]
    public void SessionWhoseEveryRuntimeIsConnectedIsRefusedAnother()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 2);
        _ = Attach(store, Key("tab-2"), "connection-2", start, maxPerSession: 2);

        _ = Assert.Throws<InvalidOperationException>(() => Attach(store, Key("tab-3"), "connection-3", start, maxPerSession: 2));
        Assert.True(store.TryGet(Key("tab-1"), out _));
    }

    [Fact]
    public void EvictionPassesOverARuntimeWithACommandInFlight()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry busy = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 2);
        UIRuntimeEntry idle = Attach(store, Key("tab-2"), "connection-2", start + TimeSpan.FromMinutes(1), maxPerSession: 2);
        ((StubRuntime)busy.Runtime).HasCommandsInFlight = true;
        _ = store.Detach("connection-1", start + TimeSpan.FromMinutes(2), out _, out _);
        _ = store.Detach("connection-2", start + TimeSpan.FromMinutes(3), out _, out _);

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-3"), "connection-3", static () => new StubRuntime(), start + TimeSpan.FromMinutes(4), Flush, MaxPerSession: 2, MaxUnclaimedPerSession: 2));

        Assert.Same(idle.Runtime, acquired.Evicted);
        Assert.True(store.TryGet(Key("tab-1"), out _));

        acquired.Evicted?.Dispose();

        // With only the busy one left to give up, the session is refused rather than losing the command's work.
        _ = Assert.Throws<InvalidOperationException>(() => Attach(store, Key("tab-4"), "connection-4", start + TimeSpan.FromMinutes(5), maxPerSession: 2));
    }

    [Fact]
    public void SessionThatCannotMakeRoomIsRefusedBeforeARuntimeIsBuilt()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);
        var built = 0;

        _ = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 1);

        _ = Assert.Throws<InvalidOperationException>(() => store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-2"), "connection-2", () =>
        {
            built++;
            return new StubRuntime();
        }, start, Flush, MaxPerSession: 1, MaxUnclaimedPerSession: 1)));

        Assert.Equal(0, built);
    }

    /// <summary>The factory runs the application's controller constructor; every other attach, render and flush must not wait on it.</summary>
    [Fact]
    public void FactoryRunsOutsideTheStoreLock()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);
        var lookedUpMeanwhile = false;

        _ = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", () =>
        {
            // Another thread, since the lock is reentrant: it would wait here if the factory held it.
            lookedUpMeanwhile = Task.Run(() => store.Count, TestContext.Current.CancellationToken).Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            return new StubRuntime();
        }, start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64));

        Assert.True(lookedUpMeanwhile);
    }

    /// <summary>Handed back rather than disposed under the store: its scope may hold a service that only disposes asynchronously.</summary>
    [Fact]
    public void RuntimeBuiltForAKeyAnotherAttachFilledFirstIsHandedBack()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);
        StubRuntime? winner = null;
        using StubRuntime loser = new();

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", () =>
        {
            winner = (StubRuntime)Attach(store, Key("tab-1"), "connection-2", start).Runtime;
            return loser;
        }, start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64));

        Assert.False(acquired.Created);
        Assert.Same(winner, acquired.Entry?.Runtime);
        Assert.Same(loser, acquired.Unused);
        Assert.False(loser.Disposed);
        Assert.False(winner!.Disposed);

        acquired.Unused?.Dispose();
    }

    /// <summary>A factory that throws must cost the session nothing: the idlest runtime is only evicted once the new one exists.</summary>
    [Fact]
    public void FactoryThatThrowsEvictsNothing()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 1);
        _ = store.Detach("connection-1", start, out _, out _);

        _ = Assert.Throws<InvalidOperationException>(() => store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-2"), "connection-2", static () => throw new InvalidOperationException("Controller failed."), start, Flush, MaxPerSession: 1, MaxUnclaimedPerSession: 1)));

        Assert.True(store.TryGet(Key("tab-1"), out _));
    }

    [Fact]
    public void CapCountsOneSessionAlone()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 1);
        _ = Attach(store, new UIRuntimeKey("session-2", "/runtime", null, "tab-1"), "connection-2", start, maxPerSession: 1);

        Assert.True(store.TryGet(Key("tab-1"), out _));
    }

    [Fact]
    public async Task RuntimeSweptOrRemovedFreesItsPlaceUnderTheCap()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry first = Attach(store, Key("tab-1"), "connection-1", start, maxPerSession: 1);
        first.MarkAdopted();
        _ = store.Detach("connection-1", start, out _, out _);

        Assert.Equal(1, await store.CleanupAsync(start + TimeSpan.FromMinutes(11), Disconnected, Unclaimed));

        _ = Attach(store, Key("tab-2"), "connection-2", start + TimeSpan.FromMinutes(12), maxPerSession: 1);

        Assert.True(store.Remove(Key("tab-2"), out _));

        _ = Attach(store, Key("tab-3"), "connection-3", start + TimeSpan.FromMinutes(13), maxPerSession: 1);

        Assert.True(store.TryGet(Key("tab-3"), out _));
    }

    /// <summary>A runtime still initializing refuses a flush; the pass must not ask it, nor mark it flushed, until it starts.</summary>
    [Fact]
    public void FlushPassesOverARuntimeItsAttachHasNotStarted()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);
        UIFlushOptions batch = new(TimeSpan.FromMilliseconds(50));

        UIRuntimeEntry entry = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", static () => new StubRuntime { HasPendingWork = true }, start, batch, MaxPerSession: 64, MaxUnclaimedPerSession: 64)).Entry!;

        Assert.Empty(store.GetRuntimesReadyToFlush(start + TimeSpan.FromSeconds(1)));

        ((StubRuntime)entry.Runtime).IsStarted = true;

        Assert.Same(entry.Runtime, Assert.Single(store.GetRuntimesReadyToFlush(start + TimeSpan.FromSeconds(1))));
    }

    [Fact]
    public void RenderReadsOnlyTheSingleStartedRuntimeOfItsSessionAndAddress()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry first = Attach(store, Key("tab-1"), "connection-1", start);
        first.MarkAdopted();

        // Still initializing: counted, but not read.
        Assert.False(store.TryGetSingle("session-1", "/runtime", null, out _));

        first.MarkInitialized();

        Assert.True(store.TryGetSingle("session-1", "/runtime", null, out IUIRuntime? single));
        Assert.Same(first.Runtime, single);

        // Another session's runtime on the same address does not make this one ambiguous; a second of its own does.
        UIRuntimeEntry other = Attach(store, new UIRuntimeKey("session-2", "/runtime", null, "tab-1"), "connection-2", start);
        other.MarkAdopted();
        other.MarkInitialized();

        Assert.True(store.TryGetSingle("session-1", "/runtime", null, out _));

        UIRuntimeEntry second = Attach(store, Key("tab-2"), "connection-3", start);
        second.MarkAdopted();
        second.MarkInitialized();

        Assert.False(store.TryGetSingle("session-1", "/runtime", null, out _));
    }

    /// <summary>
    /// A client that renders pages and never attaches leaves a runtime behind per load; past the session's unclaimed share the
    /// oldest of them goes, and a runtime a tab presented is never the one given up.
    /// </summary>
    [Fact]
    public void RenderPastTheUnclaimedShareGivesUpTheOldestUnclaimedRuntime()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry adopted = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", static () => new StubRuntime(), start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 2, Adopted: true)).Entry!;
        _ = store.Detach("connection-1", start, out _, out _);

        UIRuntimeEntry oldest = Prepare(store, "page-1", start + TimeSpan.FromSeconds(1));
        _ = Prepare(store, "page-2", start + TimeSpan.FromSeconds(2));

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("page-3"), "page-3", static () => new StubRuntime(), start + TimeSpan.FromSeconds(3), Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 2));

        Assert.True(acquired.Created);
        Assert.Same(oldest.Runtime, acquired.Evicted);
        Assert.True(adopted.IsAdopted);
        Assert.True(store.TryGet(Key("tab-1"), out _));
        Assert.Equal(3, store.Count);

        acquired.Evicted?.Dispose();
    }

    /// <summary>Renders still in flight hold their runtimes: the share only takes back what a finished render left.</summary>
    [Fact]
    public void RenderInFlightIsNeverGivenUpForTheUnclaimedShare()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        _ = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("page-1"), "page-1", static () => new StubRuntime(), start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 1));
        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("page-2"), "page-2", static () => new StubRuntime(), start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 1));

        Assert.True(acquired.Created);
        Assert.Null(acquired.Evicted);
        Assert.Equal(2, store.Count);

        acquired.Evicted?.Dispose();
    }

    /// <summary>A runtime's dispose runs application code; one that throws must not leave the rest of a sweep undisposed.</summary>
    [Fact]
    public async Task SweepDisposesEveryRuntimeWhenDisposesThrow()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry first = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", static () => new StubRuntime { ThrowOnDispose = true }, start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64)).Entry!;
        UIRuntimeEntry second = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-2"), "connection-2", static () => new StubRuntime { ThrowOnDispose = true }, start, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64)).Entry!;

        _ = store.Detach("connection-1", start, out _, out _);
        _ = store.Detach("connection-2", start, out _, out _);

        AggregateException failure = await Assert.ThrowsAsync<AggregateException>(() => store.CleanupAsync(start + TimeSpan.FromMinutes(1), Disconnected, Unclaimed).AsTask());

        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.True(((StubRuntime)first.Runtime).Disposed);
        Assert.True(((StubRuntime)second.Runtime).Disposed);
        Assert.Equal(0, store.Count);
    }

    /// <summary>
    /// A session per call is how one socket once filled the server, so the process has a cap of its own: past it the runtime that has
    /// been without a page longest goes, whatever session holds it.
    /// </summary>
    [Fact]
    public void ProcessAtItsCapGivesUpTheLongestDisconnectedRuntimeOfAnySession()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry first = AttachTo(store, "session-a", "connection-a", start);
        UIRuntimeEntry second = AttachTo(store, "session-b", "connection-b", start + TimeSpan.FromMinutes(1));
        _ = store.Detach("connection-b", start + TimeSpan.FromMinutes(2), out _, out _);
        _ = store.Detach("connection-a", start + TimeSpan.FromMinutes(3), out _, out _);

        // The flush moves a disconnected runtime's last-seen time on; the order is by when its last page left.
        second.MarkFlushed(start + TimeSpan.FromMinutes(4));

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(SessionKey("session-c"), "connection-c", static () => new StubRuntime(), start + TimeSpan.FromMinutes(5), Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64, MaxTotal: 2, Adopted: true));

        Assert.True(acquired.Created);
        Assert.Same(second.Runtime, acquired.Evicted);
        Assert.True(store.TryGet(SessionKey("session-a"), out IUIRuntime? kept));
        Assert.Same(first.Runtime, kept);
        Assert.Equal(2, store.Count);

        acquired.Evicted?.Dispose();
    }

    /// <summary>
    /// At the process's cap a runtime no tab ever presented goes before a reader's kept across a dropped connection, however much
    /// longer that one has been without a page: a flood of loads that never attach must not push out a real page.
    /// </summary>
    [Fact]
    public void ProcessAtItsCapGivesUpAnUnclaimedRuntimeBeforeAReadersOne()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry reader = AttachTo(store, "session-a", "connection-a", start);
        _ = store.Detach("connection-a", start, out _, out _);

        UIRuntimeEntry? unclaimed = store.GetOrAdd(new UIRuntimeAcquireRequest(new UIRuntimeKey("session-b", "/runtime", null, "page-b"), "page-b", static () => new StubRuntime(), start + TimeSpan.FromMinutes(1), Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64, MaxTotal: 2)).Entry;
        _ = store.Detach("page-b", start + TimeSpan.FromMinutes(1), out _, out _);

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(SessionKey("session-c"), "connection-c", static () => new StubRuntime(), start + TimeSpan.FromMinutes(2), Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64, MaxTotal: 2, Adopted: true));

        Assert.True(acquired.Created);
        Assert.Same(unclaimed!.Runtime, acquired.Evicted);
        Assert.Equal(UIRuntimeEviction.ProcessUnclaimed, acquired.Eviction);
        Assert.True(store.TryGet(SessionKey("session-a"), out IUIRuntime? kept));
        Assert.Same(reader.Runtime, kept);

        acquired.Evicted?.Dispose();
    }

    [Fact]
    public void ProcessWhoseEveryRuntimeIsInUseRefusesAnotherBeforeBuildingIt()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);
        var built = 0;

        UIRuntimeEntry busy = AttachTo(store, "session-a", "connection-a", start);
        _ = AttachTo(store, "session-b", "connection-b", start);
        ((StubRuntime)busy.Runtime).HasCommandsInFlight = true;
        _ = store.Detach("connection-a", start + TimeSpan.FromMinutes(1), out _, out _);

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(SessionKey("session-c"), "connection-c", () =>
        {
            built++;
            return new StubRuntime();
        }, start + TimeSpan.FromMinutes(2), Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64, MaxTotal: 2, Adopted: true));

        Assert.Null(acquired.Entry);
        Assert.False(acquired.Created);
        Assert.Null(acquired.Evicted);
        Assert.Equal(0, built);
        Assert.True(store.IsProcessFull(2));
        Assert.False(store.IsProcessFull(0));

        acquired.Evicted?.Dispose();
    }

    [Fact]
    public void SessionAtItsCapGivesUpAnUnclaimedRuntimeBeforeAnOlderAdoptedOne()
    {
        using UIRuntimeStore store = new();
        DateTime start = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

        UIRuntimeEntry adopted = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-1"), "connection-1", static () => new StubRuntime(), start, Flush, MaxPerSession: 2, MaxUnclaimedPerSession: 2, Adopted: true)).Entry!;
        _ = store.Detach("connection-1", start, out _, out _);

        UIRuntimeEntry unclaimed = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("page-2"), "page-2", static () => new StubRuntime(), start + TimeSpan.FromMinutes(1), Flush, MaxPerSession: 2, MaxUnclaimedPerSession: 2)).Entry!;
        _ = store.Detach("page-2", start + TimeSpan.FromMinutes(1), out _, out _);

        UIRuntimeAcquireResult acquired = store.GetOrAdd(new UIRuntimeAcquireRequest(Key("tab-3"), "connection-3", static () => new StubRuntime(), start + TimeSpan.FromMinutes(2), Flush, MaxPerSession: 2, MaxUnclaimedPerSession: 2, Adopted: true));

        Assert.True(acquired.Created);
        Assert.Same(unclaimed.Runtime, acquired.Evicted);
        Assert.True(store.TryGet(Key("tab-1"), out IUIRuntime? kept));
        Assert.Same(adopted.Runtime, kept);

        acquired.Evicted?.Dispose();
    }

    private static UIRuntimeKey SessionKey(string sessionId)
        => new(sessionId, "/runtime", null, "tab");

    private static UIRuntimeEntry AttachTo(UIRuntimeStore store, string sessionId, string instanceId, DateTime utcNow)
        => store.GetOrAdd(new UIRuntimeAcquireRequest(SessionKey(sessionId), instanceId, static () => new StubRuntime(), utcNow, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 64, MaxTotal: 2, Adopted: true)).Entry
            ?? throw UIRuntimeStore.ProcessFull(2);

    private static UIRuntimeEntry Prepare(UIRuntimeStore store, string pageId, DateTime utcNow)
    {
        UIRuntimeEntry entry = store.GetOrAdd(new UIRuntimeAcquireRequest(Key(pageId), pageId, static () => new StubRuntime(), utcNow, Flush, MaxPerSession: 64, MaxUnclaimedPerSession: 2)).Entry!;
        _ = store.Detach(pageId, utcNow, out _, out _);

        return entry;
    }

    private static UIRuntimeKey Key(string windowId)
        => new("session-1", "/runtime", null, windowId);

    private static UIRuntimeEntry Attach(UIRuntimeStore store, UIRuntimeKey key, string instanceId, DateTime utcNow, int maxPerSession = 64)
        => store.GetOrAdd(new UIRuntimeAcquireRequest(key, instanceId, static () => new StubRuntime(), utcNow, Flush, MaxPerSession: maxPerSession, MaxUnclaimedPerSession: maxPerSession)).Entry
            ?? throw UIRuntimeStore.SessionFull(maxPerSession);

    /// <summary>Enough of a runtime for the store to hold and dispose; nothing here is ever called.</summary>
    private sealed class StubRuntime : IUIRuntime
    {
        public bool IsInitialized => false;
        public bool IsStarted { get; set; }
        public bool IsStopped => false;
        public bool HasPendingWork { get; init; }
        public bool HasCommandsInFlight { get; set; }
        public bool ThrowOnDispose { get; init; }
        public bool Disposed { get; private set; }
        public UIHandle Handle => throw new NotSupportedException();
        public IReadOnlyCollection<string> AttachedInstanceIds => [];
        public CompiledView View => throw new NotSupportedException();
        public IUIController Controller => throw new NotSupportedException();

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<ServerChangeSet> BuildAttachChangesAsync(string instanceId, IReadOnlyCollection<UIBindingId> bindingIds, long? since = null, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<UIRenderSnapshot> BuildRenderSnapshotAsync(string pageId, IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(new UIRenderSnapshot { Changes = ServerChangeSet.Empty });
        public Task<ServerChangeSet> BuildConsistentSnapshotAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public ServerChangeSet ChangesFor(string instanceId, ServerChangeSet changes) => changes.For(instanceId);
        public Task<ServerChangeSet> BuildInitialChangeSetAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<IReadOnlyList<ServerCollectionChangeUIUpdate>> BuildInitialCollectionChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ServerCollectionChangeUIUpdate>>([]);
        public Task<ServerChangeSet> ProcessChangeSetFromUIAsync(UIHandle invoker, ClientChangeSet changeSet, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task<UICommandExecutionResult> ProcessEventAsync(UIHandle invoker, UICommandRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<UICommandExecutionResult> RequestLeaveAsync(UIHandle invoker, string target, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<UICommandExecutionResult> NavigateInPlaceAsync(UIHandle invoker, UINavigationRequest navigation, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ServerChangeSet> RequestItemWindowAsync(UIItemWindowClientRequest request, CancellationToken cancellationToken = default) => Task.FromResult(ServerChangeSet.Empty);
        public Task InvokeAsync(Action action, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task InvokeAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IReadOnlyList<ClientEffect> ResolveEffects(IReadOnlyList<ClientEffect> effects) => throw new NotSupportedException();
        public void RequestFullResync() => throw new NotSupportedException();
        public void Post(Func<CancellationToken, Task> action) => throw new NotSupportedException();
        public Task WhenPostedRanAsync() => Task.CompletedTask;
        public void Start(Func<CancellationToken, Task> action) => throw new NotSupportedException();
        public bool HasViewers => false;

        public bool HasVisibleViewers => false;
        public Task SendEffectsToAllAsync(IReadOnlyList<ClientEffect> effects, UIHandle? except = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task SendEffectsToAsync(IReadOnlyList<UIHandle> pages, IReadOnlyList<ClientEffect> effects, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Disposed = true;

            return ThrowOnDispose
                ? ValueTask.FromException(new InvalidOperationException("The runtime's dispose failed."))
                : ValueTask.CompletedTask;
        }
    }
}
