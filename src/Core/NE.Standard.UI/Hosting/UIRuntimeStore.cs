using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Hosting;

internal sealed class UIRuntimeStore : IDisposable, IAsyncDisposable
{
    internal static readonly TimeSpan CoalescedFlushDelay = TimeSpan.FromMilliseconds(8);

    private readonly Lock _sync = new();
    private readonly Dictionary<UIRuntimeKey, UIRuntimeEntry> _entries = [];
    private readonly Dictionary<string, UIRuntimeKey> _instanceKeys = [with(StringComparer.Ordinal)];
    // Each session's keys, kept beside the entries so the cap and every per-session lookup read one session, not the whole store.
    private readonly Dictionary<string, List<UIRuntimeKey>> _sessionKeys = [with(StringComparer.Ordinal)];
    private readonly HashSet<UIRuntimeEntry> _dirtyEntries = [with(ReferenceEqualityComparer.Instance)];
    private readonly HashSet<UIRuntimeEntry> _polledEntries = [with(ReferenceEqualityComparer.Instance)];
    private int _dirtyOrPolledCount;
    private Action<DateTime>? _dirtyWake;
    // Reused by the flush pass so an empty interval allocates nothing; guarded by its own lock rather than the scheduler's
    // one-at-a-time promise, since a second caller (e.g. a benchmark) could read a list mid-clear.
    private readonly Lock _flushSync = new();
    private readonly List<UIRuntimeEntry> _flushCandidates = [];
    private readonly List<UIRuntimeEntry> _flushReady = [];

    /// <summary>How many runtimes the store holds, for the runtime count the host's meter observes.</summary>
    public int Count
    {
        get
        {
            lock (_sync)
                return _entries.Count;
        }
    }

    /// <summary>How many connections are attached to a runtime of the store: the open pages, for the host's meter.</summary>
    public int AttachedCount
    {
        get
        {
            lock (_sync)
                return _instanceKeys.Count;
        }
    }

    public bool TryGet(UIRuntimeKey key, out IUIRuntime? runtime)
    {
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out UIRuntimeEntry? entry))
            {
                runtime = entry.Runtime;
                return true;
            }

            runtime = null;
            return false;
        }
    }

    /// <summary>
    /// The entry <paramref name="handle"/> is attached to on <paramref name="route"/>, resolved from its instance id under the store's lock.
    /// </summary>
    public bool TryGetAttachedEntry(UIHandle handle, string route, [NotNullWhen(true)] out UIRuntimeEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);

        handle.Instance.Validate();

        var instanceId = handle.Instance.Id;
        var windowId = handle.Instance.WindowId;

        lock (_sync)
        {
            if (_instanceKeys.TryGetValue(instanceId, out UIRuntimeKey key)
                && StringComparer.Ordinal.Equals(key.SessionId, handle.Session.SessionId)
                && StringComparer.OrdinalIgnoreCase.Equals(key.Route, route)
                && (key.WindowId is null || StringComparer.Ordinal.Equals(key.WindowId, windowId))
                && _entries.TryGetValue(key, out UIRuntimeEntry? found)
                && found.HasInstance(instanceId))
            {
                entry = found;
                return true;
            }

            entry = null;
            return false;
        }
    }

    /// <summary>
    /// The entry <paramref name="instanceId"/> is attached to — its runtime, and the per-entry session-activity throttle.
    /// </summary>
    public bool TryGetAttachedEntry(UIRuntimeKey key, string instanceId, [NotNullWhen(true)] out UIRuntimeEntry? entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        lock (_sync)
        {
            if (_entries.TryGetValue(key, out UIRuntimeEntry? found) && found.HasInstance(instanceId))
            {
                entry = found;
                return true;
            }

            entry = null;
            return false;
        }
    }

    /// <summary>
    /// The runtime for a key once its creating attach has started it — what a page render may read; one still initializing
    /// is answered as absent.
    /// </summary>
    public bool TryGetStarted(UIRuntimeKey key, out IUIRuntime? runtime)
    {
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out UIRuntimeEntry? entry) && entry.Initialization.IsCompletedSuccessfully)
            {
                runtime = entry.Runtime;
                return true;
            }

            runtime = null;
            return false;
        }
    }

    /// <summary>
    /// The one runtime this session has on this address, when it has exactly one and its creating attach has started it.
    /// </summary>
    public bool TryGetSingle(string sessionId, string route, string? identity, out IUIRuntime? runtime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);

        runtime = null;

        lock (_sync)
        {
            if (!_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys))
                return false;

            UIRuntimeEntry? single = null;

            for (var i = 0; i < keys.Count; i++)
            {
                UIRuntimeKey key = keys[i];

                if (!StringComparer.Ordinal.Equals(key.Route, route) || !StringComparer.Ordinal.Equals(key.Identity, identity))
                    continue;

                UIRuntimeEntry entry = _entries[key];

                // A runtime no page ever presented is the render's own provisional one, holding nothing it could not build itself.
                if (!entry.IsAdopted)
                    continue;

                if (single is not null)
                    return false;

                single = entry;
            }

            // Counted while it initializes, but not read: its state is not the page's yet.
            if (single is null || !single.Initialization.IsCompletedSuccessfully)
                return false;

            runtime = single.Runtime;
            return true;
        }
    }

    /// <summary>The entry for a key, created when there is none, within the session's limits and the process's.</summary>
    /// <remarks>
    /// Past a limit the session gives up its longest-idle runtime nobody uses (<see cref="UIRuntimeAcquireResult.Evicted"/>) — an
    /// unclaimed one for a page render's (<see cref="UIRuntimeAcquireRequest.Adopted"/> false) — and is refused when every one is in
    /// use; past <see cref="UIRuntimeAcquireRequest.MaxTotal"/> (zero is none) the process gives up its longest-disconnected runtime,
    /// whatever session holds it, one no tab ever presented first, and refuses likewise; <see cref="UIRuntimeAcquireResult.Eviction"/>
    /// says which rule gave one up. The factory runs the application's controller constructor, so it runs outside the lock every
    /// attach, render lookup, flush and cleanup waits on; a runtime the second look finds no place for is
    /// <see cref="UIRuntimeAcquireResult.Unused"/>. The caller disposes both asynchronously: a scope holding a service that is only
    /// <see cref="IAsyncDisposable"/> refuses a synchronous dispose.
    /// </remarks>
    public UIRuntimeAcquireResult GetOrAdd(UIRuntimeAcquireRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.InstanceId);
        ArgumentNullException.ThrowIfNull(request.Factory);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.MaxPerSession, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.MaxUnclaimedPerSession, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(request.MaxTotal);

        request.Flush.Validate();

        UIRuntimeKey key = request.Key;
        var instanceId = request.InstanceId;
        DateTime utcNow = request.UtcNow;
        var adopted = request.Adopted;
        var maxPerSession = request.MaxPerSession;
        var maxUnclaimedPerSession = request.MaxUnclaimedPerSession;
        var maxTotal = request.MaxTotal;

        var created = false;
        var attached = false;
        var activeInstances = 0;
        IUIRuntime? evicted = null;
        UIRuntimeEviction eviction = UIRuntimeEviction.None;
        IUIRuntime? unused = null;

        UIRuntimeEntry? existing;
        IUIRuntime? detachedFrom = null;

        lock (_sync)
        {
            if (_entries.TryGetValue(key, out existing))
            {
                AttachNoLock(existing, key, instanceId, utcNow, adopted, out attached, out activeInstances, out detachedFrom);
            }
            else
            {
                // Refused before anything is built when nothing could make room.
                if (IsFullNoLock(key.SessionId, maxPerSession) && !TryFindEvictableNoLock(key.SessionId, unclaimedOnly: false, out _))
                    throw SessionFull(maxPerSession);

                // Answered with nothing rather than thrown: the caller tells the process's refusal from a session's and reports it.
                if (IsProcessFullNoLock(maxTotal) && !TryFindLongestDisconnectedNoLock(out _, out _))
                    return default;
            }
        }

        if (existing is not null)
        {
            (detachedFrom as IUIRuntimeConnectionUpdater)?.DetachConnection(instanceId);
            return new UIRuntimeAcquireResult(existing, Created: false, attached, activeInstances, Evicted: null, UIRuntimeEviction.None, Unused: null);
        }

        IUIRuntime runtime = request.Factory();
        UIRuntimeEntry? entry;

        lock (_sync)
        {
            if (!_entries.TryGetValue(key, out entry))
            {
                // A render's runtime makes room from its own kind first: a client that never attaches (a crawler, a prefetch)
                // would otherwise fill the session's whole cap with runtimes nobody will claim. One still rendering is kept.
                if (!adopted && CountUnclaimedNoLock(key.SessionId) >= maxUnclaimedPerSession && TryEvictIdlestNoLock(key.SessionId, unclaimedOnly: true, out evicted))
                    eviction = UIRuntimeEviction.SessionUnclaimed;

                var sessionRoom = !IsFullNoLock(key.SessionId, maxPerSession);

                if (!sessionRoom && evicted is null && TryEvictIdlestNoLock(key.SessionId, unclaimedOnly: false, out evicted))
                {
                    sessionRoom = true;
                    eviction = UIRuntimeEviction.SessionFull;
                }

                // A session that gave one up made the process's room too: the count never passes the limit, so one is all it takes.
                if (sessionRoom && (evicted is not null || !IsProcessFullNoLock(maxTotal) || TryEvictLongestDisconnectedNoLock(out evicted, out eviction)))
                {
                    entry = new UIRuntimeEntry(runtime, request.Flush);
                    AddEntryNoLock(key, entry);
                    created = true;
                }
            }

            if (entry is not null)
                AttachNoLock(entry, key, instanceId, utcNow, adopted, out attached, out activeInstances, out detachedFrom);
        }

        (detachedFrom as IUIRuntimeConnectionUpdater)?.DetachConnection(instanceId);

        if (!created)
            unused = runtime;

        return new UIRuntimeAcquireResult(entry, created, attached, activeInstances, evicted, eviction, unused);
    }

    private void AttachNoLock(UIRuntimeEntry entry, UIRuntimeKey key, string instanceId, DateTime utcNow, bool adopted, out bool attached, out int activeInstances, out IUIRuntime? detachedFrom)
    {
        detachedFrom = DetachFromPreviousEntryNoLock(instanceId, key, utcNow);

        // A real tab presenting it: it stops being a render's provisional entry, see UIRuntimeEntry.IsAdopted.
        if (adopted)
            entry.MarkAdopted();

        attached = entry.Attach(instanceId, utcNow);
        activeInstances = entry.ConnectionCount;
        _instanceKeys[instanceId] = key;
    }

    /// <summary>
    /// Releases an instance from whatever entry it was mapped to before, when it is attaching to a different key, returning the
    /// runtime it left so its connection is detached too.
    /// </summary>
    private IUIRuntime? DetachFromPreviousEntryNoLock(string instanceId, UIRuntimeKey key, DateTime utcNow)
    {
        if (!_instanceKeys.TryGetValue(instanceId, out UIRuntimeKey previousKey) || previousKey.Equals(key))
            return null;

        return _entries.TryGetValue(previousKey, out UIRuntimeEntry? previousEntry) && previousEntry.Detach(instanceId, utcNow)
            ? previousEntry.Runtime
            : null;
    }

    private bool IsFullNoLock(string sessionId, int maxPerSession)
        => _sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys) && keys.Count >= maxPerSession;

    private int CountUnclaimedNoLock(string sessionId)
    {
        if (!_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys))
            return 0;

        var unclaimed = 0;

        for (var i = 0; i < keys.Count; i++)
        {
            if (!_entries[keys[i]].IsAdopted)
                unclaimed++;
        }

        return unclaimed;
    }

    /// <summary>
    /// The session's longest-idle runtime that may be taken away (no tab attached, and no command running whose work would
    /// be lost with it), among its unclaimed ones only when <paramref name="unclaimedOnly"/>.
    /// </summary>
    private bool TryFindEvictableNoLock(string sessionId, bool unclaimedOnly, out UIRuntimeKey key)
    {
        UIRuntimeKey? idlestUnclaimed = null;
        UIRuntimeKey? idlestAdopted = null;
        DateTime unclaimedSince = DateTime.MaxValue;
        DateTime adoptedSince = DateTime.MaxValue;

        if (_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys))
        {
            for (var i = 0; i < keys.Count; i++)
            {
                UIRuntimeEntry entry = _entries[keys[i]];

                if (entry.IsConnected || entry.Runtime.HasCommandsInFlight)
                    continue;

                DateTime idleSince = entry.DisconnectedAtUtc ?? entry.LastSeenAtUtc;

                if (!entry.IsAdopted)
                {
                    if (idleSince < unclaimedSince)
                    {
                        idlestUnclaimed = keys[i];
                        unclaimedSince = idleSince;
                    }
                }
                else if (!unclaimedOnly && idleSince < adoptedSince)
                {
                    idlestAdopted = keys[i];
                    adoptedSince = idleSince;
                }
            }
        }

        UIRuntimeKey? picked = idlestUnclaimed ?? idlestAdopted;

        key = picked.GetValueOrDefault();

        return picked.HasValue;
    }

    /// <summary>The refusal of a session that holds as many runtimes as it may.</summary>
    public static InvalidOperationException SessionFull(int maxPerSession)
        => new($"This session already holds {maxPerSession} open pages, the most one session may hold (UIPersistenceOptions.MaxRuntimesPerSession).");

    /// <summary>Whether the process holds as many runtimes as it may; zero is no limit.</summary>
    public bool IsProcessFull(int maxTotal)
    {
        lock (_sync)
            return IsProcessFullNoLock(maxTotal);
    }

    private bool IsProcessFullNoLock(int maxTotal)
        => maxTotal > 0 && _entries.Count >= maxTotal;

    /// <summary>
    /// The process's runtime that has been without a page longest, of any session, that may be taken away (no tab attached, no command
    /// running) — one no tab ever presented before any a tab has.
    /// </summary>
    /// <remarks>
    /// Unclaimed first: a flood of page loads that never attach must not push out a real reader's runtime kept across a dropped
    /// connection. By the time its last tab left, not by its last-seen time, which a flush of a disconnected runtime moves on. Walks the
    /// whole store, but only for a runtime being built at the limit.
    /// </remarks>
    private bool TryFindLongestDisconnectedNoLock(out UIRuntimeKey key, out bool unclaimed)
    {
        UIRuntimeKey? oldestAdopted = null;
        UIRuntimeKey? oldestUnclaimed = null;
        DateTime adoptedAt = DateTime.MaxValue;
        DateTime unclaimedAt = DateTime.MaxValue;

        foreach (KeyValuePair<UIRuntimeKey, UIRuntimeEntry> pair in _entries)
        {
            if (pair.Value.DisconnectedAtUtc is not DateTime disconnectedAt || pair.Value.Runtime.HasCommandsInFlight)
                continue;

            if (!pair.Value.IsAdopted)
            {
                if (disconnectedAt < unclaimedAt)
                {
                    oldestUnclaimed = pair.Key;
                    unclaimedAt = disconnectedAt;
                }
            }
            else if (disconnectedAt < adoptedAt)
            {
                oldestAdopted = pair.Key;
                adoptedAt = disconnectedAt;
            }
        }

        unclaimed = oldestUnclaimed.HasValue;
        key = oldestUnclaimed ?? oldestAdopted.GetValueOrDefault();

        return oldestUnclaimed.HasValue || oldestAdopted.HasValue;
    }

    /// <summary>The refusal of a new runtime when the process holds as many as it may and none can be given up.</summary>
    public static InvalidOperationException ProcessFull(int maxTotal)
        => new($"The server already holds {maxTotal} pages, each with a tab connected or a command running, the most it may hold (UIPersistenceOptions.MaxRuntimesTotal).");

    private bool TryEvictLongestDisconnectedNoLock([NotNullWhen(true)] out IUIRuntime? evicted, out UIRuntimeEviction eviction)
    {
        evicted = null;
        eviction = UIRuntimeEviction.None;

        if (!TryFindLongestDisconnectedNoLock(out UIRuntimeKey key, out var unclaimed) || !RemoveEntryNoLock(key, out UIRuntimeEntry? entry))
            return false;

        evicted = entry.Runtime;
        eviction = unclaimed ? UIRuntimeEviction.ProcessUnclaimed : UIRuntimeEviction.ProcessDisconnected;

        return true;
    }

    private bool TryEvictIdlestNoLock(string sessionId, bool unclaimedOnly, [NotNullWhen(true)] out IUIRuntime? evicted)
    {
        evicted = null;

        if (!TryFindEvictableNoLock(sessionId, unclaimedOnly, out UIRuntimeKey key) || !RemoveEntryNoLock(key, out UIRuntimeEntry? entry))
            return false;

        evicted = entry.Runtime;

        return true;
    }

    /// <summary>Takes an entry away with its instances' mappings, keeping the session's index.</summary>
    private bool RemoveEntryNoLock(UIRuntimeKey key, [NotNullWhen(true)] out UIRuntimeEntry? entry)
    {
        if (!_entries.Remove(key, out entry))
            return false;

        entry.IsRegistered = false;
        entry.ClearDirtySignal();
        _ = _dirtyEntries.Remove(entry);
        _ = _polledEntries.Remove(entry);
        UpdateDirtyOrPolledCountNoLock();

        if (entry.Runtime is UIRuntime uiRuntime)
            uiRuntime.UnbindStoreEntry(entry);

        foreach (var instanceId in entry.InstanceIds)
            _ = _instanceKeys.Remove(instanceId);

        List<UIRuntimeKey> keys = _sessionKeys[key.SessionId];
        _ = keys.Remove(key);

        if (keys.Count == 0)
            _ = _sessionKeys.Remove(key.SessionId);

        return true;
    }

    private void AddEntryNoLock(UIRuntimeKey key, UIRuntimeEntry entry)
    {
        _entries.Add(key, entry);
        entry.IsRegistered = true;

        if (!_sessionKeys.TryGetValue(key.SessionId, out List<UIRuntimeKey>? keys))
        {
            keys = [];
            _sessionKeys.Add(key.SessionId, keys);
        }

        keys.Add(key);

        if (entry.Runtime is UIRuntime { UsesPushDirtyTracking: true } uiRuntime)
        {
            uiRuntime.BindStoreEntry(this, entry);

            if (entry.Flush.Interval != Timeout.InfiniteTimeSpan && uiRuntime.HasPendingWork && entry.TryClaimDirtySignal())
                _ = _dirtyEntries.Add(entry);
        }
        else if (entry.Flush.Interval != Timeout.InfiniteTimeSpan)
        {
            _ = _polledEntries.Add(entry);
        }

        UpdateDirtyOrPolledCountNoLock();
    }

    internal void SetDirtyWake(Action<DateTime> dirtyWake)
    {
        ArgumentNullException.ThrowIfNull(dirtyWake);

        lock (_sync)
            _dirtyWake = dirtyWake;
    }

    public void MarkDirty(UIRuntimeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Action<DateTime>? dirtyWake;
        DateTime dueUtc = default;

        lock (_sync)
        {
            if (!entry.IsRegistered || entry.Flush.Interval == Timeout.InfiniteTimeSpan)
            {
                entry.ClearDirtySignal();
                return;
            }

            _ = _dirtyEntries.Add(entry);
            UpdateDirtyOrPolledCountNoLock();

            dirtyWake = _dirtyWake;

            if (dirtyWake is not null)
                dueUtc = ComputeDirtyWakeUtc(entry, DateTime.UtcNow);
        }

        dirtyWake?.Invoke(dueUtc);
    }

    private static DateTime ComputeDirtyWakeUtc(UIRuntimeEntry entry, DateTime utcNow)
    {
        DateTime coalesced = utcNow + CoalescedFlushDelay;
        DateTime nextAllowed = entry.NextFlushAtUtc;

        return nextAllowed > coalesced ? nextAllowed : coalesced;
    }

    private void UpdateDirtyOrPolledCountNoLock()
        => Volatile.Write(ref _dirtyOrPolledCount, _dirtyEntries.Count + _polledEntries.Count);

    public bool Detach(string instanceId, DateTime utcNow, out IUIRuntime? runtime, out int activeInstances)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        lock (_sync)
        {
            if (_instanceKeys.TryGetValue(instanceId, out UIRuntimeKey key))
            {
                if (_entries.ContainsKey(key))
                    return DetachNoLock(key, instanceId, utcNow, out runtime, out activeInstances);

                _ = _instanceKeys.Remove(instanceId);
            }

            runtime = null;
            activeInstances = 0;

            return false;
        }
    }

    public bool Detach(UIRuntimeKey key, string instanceId, DateTime utcNow, out IUIRuntime? runtime, out int activeInstances)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        lock (_sync)
            return DetachNoLock(key, instanceId, utcNow, out runtime, out activeInstances);
    }

    private bool DetachNoLock(UIRuntimeKey key, string instanceId, DateTime utcNow, out IUIRuntime? runtime, out int activeInstances)
    {
        activeInstances = 0;

        if (!_entries.TryGetValue(key, out UIRuntimeEntry? entry))
        {
            runtime = null;
            return false;
        }

        runtime = entry.Runtime;

        if (!entry.Detach(instanceId, utcNow))
            return false;

        activeInstances = entry.ConnectionCount;
        _ = _instanceKeys.Remove(instanceId);

        return true;
    }

    /// <summary>
    /// Moves a runtime the page render prepared onto the key its client turned out to need, and answers
    /// whether it survived the move.
    /// </summary>
    /// <remarks>
    /// When the target key already has a runtime, the prepared one is returned via <paramref name="discarded"/> for the caller to dispose.
    /// </remarks>
    public bool Rekey(UIRuntimeKey from, UIRuntimeKey to, out IUIRuntime? discarded)
    {
        discarded = null;

        if (from.Equals(to))
            return false;

        lock (_sync)
        {
            if (!RemoveEntryNoLock(from, out UIRuntimeEntry? entry))
                return false;

            if (_entries.ContainsKey(to))
            {
                discarded = entry.Runtime;
                return false;
            }

            AddEntryNoLock(to, entry);

            foreach (var instanceId in entry.InstanceIds)
                _instanceKeys[instanceId] = to;

            return true;
        }
    }

    public bool HoldsEntry(UIRuntimeKey key, string runtimeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimeId);

        lock (_sync)
            return _entries.TryGetValue(key, out UIRuntimeEntry? entry) && string.Equals(entry.Id, runtimeId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Moves a runtime to another key with one page, <paramref name="kept"/> moved to <paramref name="session"/> with it and every other
    /// page it holds let go of; answers the runtime moved, none where there was none to move, and the instances let go of for the
    /// caller to detach from the runtime too.
    /// </summary>
    /// <remarks>
    /// One step under the lock, so an attach to the old key cannot slip in between the release and the move, and a lookup by the page's
    /// handle that missed the old key finds the new one once it reads the handle again.
    /// </remarks>
    public IUIRuntime? Move(UIRuntimeKey from, UIRuntimeKey to, UIHandle kept, IUserSessionContext session, DateTime utcNow, out string[] released)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(session);

        released = [];

        lock (_sync)
        {
            if (_entries.ContainsKey(to) || !RemoveEntryNoLock(from, out UIRuntimeEntry? entry))
                return null;

            List<string>? others = null;

            foreach (var instanceId in entry.InstanceIds)
            {
                if (StringComparer.Ordinal.Equals(instanceId, kept.Instance.Id))
                {
                    _instanceKeys[instanceId] = to;
                    continue;
                }

                _ = entry.Detach(instanceId, utcNow);
                (others ??= []).Add(instanceId);
            }

            AddEntryNoLock(to, entry);
            kept.MoveSession(session);
            released = others is null ? [] : [.. others];

            return entry.Runtime;
        }
    }

    /// <summary>
    /// Takes away every runtime this tab holds on an address other than the one it is on, and answers them
    /// for disposal.
    /// </summary>
    public IUIRuntime[] RemoveWindowEntriesExcept(string sessionId, string windowId, UIRuntimeKey keep)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);

        lock (_sync)
        {
            if (!_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys))
                return [];

            List<UIRuntimeKey>? staleKeys = null;

            for (var i = 0; i < keys.Count; i++)
            {
                UIRuntimeKey key = keys[i];

                if (key.Equals(keep) || !StringComparer.Ordinal.Equals(key.WindowId, windowId))
                    continue;

                staleKeys ??= [];
                staleKeys.Add(key);
            }

            if (staleKeys is null)
                return [];

            IUIRuntime[] removed = new IUIRuntime[staleKeys.Count];

            for (var i = 0; i < staleKeys.Count; i++)
            {
                _ = RemoveEntryNoLock(staleKeys[i], out UIRuntimeEntry? entry);

                removed[i] = entry!.Runtime;
            }

            return removed;
        }
    }

    /// <summary>
    /// The runtimes a session holds but <paramref name="except"/> on which a tab keeps a stay (<see cref="UIRuntime.HoldsPageStays"/>),
    /// read off the session's own index. Asked on every attach: where no runtime holds one, nothing is allocated.
    /// </summary>
    public UIRuntime[] GetSessionRuntimesHoldingStaysExcept(string sessionId, UIRuntimeKey except)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        lock (_sync)
        {
            if (!_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys) || keys.Count < 2)
                return [];

            List<UIRuntime>? holding = null;

            for (var i = 0; i < keys.Count; i++)
            {
                if (!keys[i].Equals(except) && _entries[keys[i]].Runtime is UIRuntime { HoldsPageStays: true } runtime)
                    (holding ??= []).Add(runtime);
            }

            return holding is null ? [] : [.. holding];
        }
    }

    /// <summary>The keys of every runtime a session holds, read off the session's own index.</summary>
    public UIRuntimeKey[] GetSessionKeys(string sessionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        lock (_sync)
            return _sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys) ? [.. keys] : [];
    }

    /// <summary>
    /// Takes away every runtime a session holds but <paramref name="keep"/>, and answers them for the caller to end.
    /// </summary>
    public IUIRuntime[] RemoveSession(string sessionId, UIRuntimeKey? keep)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        lock (_sync)
        {
            if (!_sessionKeys.TryGetValue(sessionId, out List<UIRuntimeKey>? keys))
                return [];

            UIRuntimeKey[] ended = [.. keys];
            List<IUIRuntime> removed = [with(ended.Length)];

            for (var i = 0; i < ended.Length; i++)
            {
                if (ended[i].Equals(keep) || !RemoveEntryNoLock(ended[i], out UIRuntimeEntry? entry))
                    continue;

                removed.Add(entry.Runtime);
            }

            return [.. removed];
        }
    }

    public bool Remove(UIRuntimeKey key, out IUIRuntime? runtime)
    {
        lock (_sync)
        {
            if (!RemoveEntryNoLock(key, out UIRuntimeEntry? entry))
            {
                runtime = null;
                return false;
            }

            runtime = entry.Runtime;
            return true;
        }
    }

    /// <summary>The runtimes with something to send, marked as flushed so the next interval skips them.</summary>
    /// <remarks>
    /// Checking a runtime's work reads its controller — application code — so this runs outside the store's lock, or a slow
    /// controller would stall every attach. Candidates are copied into a store-owned buffer, so an empty interval allocates nothing.
    /// </remarks>
    public IUIRuntime[] GetRuntimesReadyToFlush(DateTime utcNow)
    {
        if (Volatile.Read(ref _dirtyOrPolledCount) == 0)
            return [];

        lock (_flushSync)
            return SelectRuntimesReadyToFlush(utcNow);
    }

    private IUIRuntime[] SelectRuntimesReadyToFlush(DateTime utcNow)
    {
        Action<DateTime>? dirtyWake = null;
        DateTime? nextRemainingUtc = null;

        lock (_sync)
        {
            _flushCandidates.Clear();

            foreach (UIRuntimeEntry entry in _dirtyEntries)
            {
                // One its creating attach has not started yet has nothing to send and refuses a flush; left in the dirty set,
                // it is picked up the tick after it starts.
                if (entry.ShouldFlush(utcNow) && entry.Runtime.IsStarted)
                    _flushCandidates.Add(entry);
            }

            for (var i = 0; i < _flushCandidates.Count; i++)
            {
                UIRuntimeEntry candidate = _flushCandidates[i];
                _ = _dirtyEntries.Remove(candidate);
                candidate.ClearDirtySignal();
            }

            if (_dirtyEntries.Count > 0 && _dirtyWake is not null)
            {
                dirtyWake = _dirtyWake;

                foreach (UIRuntimeEntry waiting in _dirtyEntries)
                {
                    DateTime due = ComputeDirtyWakeUtc(waiting, utcNow);

                    if (nextRemainingUtc is null || due < nextRemainingUtc.Value)
                        nextRemainingUtc = due;
                }
            }

            foreach (UIRuntimeEntry entry in _polledEntries)
            {
                if (entry.ShouldFlush(utcNow) && entry.Runtime.IsStarted)
                    _flushCandidates.Add(entry);
            }

            UpdateDirtyOrPolledCountNoLock();
        }

        if (dirtyWake is not null && nextRemainingUtc is DateTime wakeUtc)
            dirtyWake(wakeUtc);

        if (_flushCandidates.Count == 0)
            return [];

        _flushReady.Clear();

        for (var i = 0; i < _flushCandidates.Count; i++)
        {
            // An idle runtime is left unmarked, so the tick after work arrives picks it up instead of waiting a fresh interval.
            if (_flushCandidates[i].Runtime.HasPendingWork)
                _flushReady.Add(_flushCandidates[i]);
        }

        if (_flushReady.Count == 0)
            return [];

        IUIRuntime[] result = new IUIRuntime[_flushReady.Count];

        lock (_sync)
        {
            for (var i = 0; i < _flushReady.Count; i++)
            {
                _flushReady[i].MarkFlushed(utcNow);
                result[i] = _flushReady[i].Runtime;
            }
        }

        return result;
    }

    public async ValueTask<int> CleanupAsync(DateTime utcNow, TimeSpan retention, TimeSpan unclaimedRetention)
    {
        if (retention < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(retention), retention, "Retention cannot be negative.");

        if (unclaimedRetention < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(unclaimedRetention), unclaimedRetention, "Unclaimed retention cannot be negative.");

        List<IUIRuntime> removed = [];
        List<UIRuntimeKey> removedKeys = [];
        List<CancellationTokenSource[]>? ended = null;

        lock (_sync)
        {
            foreach (KeyValuePair<UIRuntimeKey, UIRuntimeEntry> pair in _entries)
            {
                // Taken out under this lock, which an attach takes too: a page coming back either keeps its work or finds it ended.
                if (!pair.Value.IsPastRetention(utcNow, retention, unclaimedRetention))
                {
                    // A tab away past the retention from a runtime other tabs keep: its own work ends, as the runtime's would.
                    if (pair.Value.Runtime is UIRuntime kept && kept.TakeLeftPageStays(utcNow, retention) is { } left)
                        (ended ??= []).Add(left);

                    continue;
                }

                // Its retention is what the background work of its pages lived on: ended now, the runtime goes at a later sweep.
                if (pair.Value.Runtime.HasCommandsInFlight)
                {
                    if (pair.Value.Runtime is UIRuntime running && running.TakePageStays() is { } stays)
                        (ended ??= []).Add(stays);

                    continue;
                }

                removedKeys.Add(pair.Key);
                removed.Add(pair.Value.Runtime);
            }

            for (var i = 0; i < removedKeys.Count; i++)
                _ = RemoveEntryNoLock(removedKeys[i], out _);
        }

        // Outside the lock: a cancelled command's continuations may run here, and read the store.
        if (ended is not null)
        {
            for (var i = 0; i < ended.Count; i++)
                UIRuntime.CancelStays(ended[i]);
        }

        await DisposeAllAsync(removed).ConfigureAwait(false);

        return removed.Count;
    }

    /// <summary>Disposes every runtime even when one throws, then throws what failed.</summary>
    /// <remarks>A runtime's dispose runs application code; one that throws must not leave the rest holding their scopes and pumps.</remarks>
    private static async ValueTask DisposeAllAsync(IReadOnlyList<IUIRuntime> runtimes)
    {
        List<Exception>? failures = null;

        for (var i = 0; i < runtimes.Count; i++)
        {
            try
            {
                await runtimes[i].DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is not null)
            throw new AggregateException("Disposing one or more UI runtimes failed.", failures);
    }

    public ValueTask DisposeAsync()
        => DisposeAllAsync(ClearAll());

    public void Dispose()
    {
        IUIRuntime[] runtimes = ClearAll();
        List<Exception>? failures = null;

        for (var i = 0; i < runtimes.Length; i++)
        {
            try
            {
                runtimes[i].Dispose();
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is not null)
            throw new AggregateException("Disposing one or more UI runtimes failed.", failures);
    }

    private IUIRuntime[] ClearAll()
    {
        lock (_sync)
        {
            IUIRuntime[] runtimes = new IUIRuntime[_entries.Count];
            var index = 0;

            foreach (UIRuntimeEntry entry in _entries.Values)
            {
                entry.IsRegistered = false;
                entry.ClearDirtySignal();

                if (entry.Runtime is UIRuntime uiRuntime)
                    uiRuntime.UnbindStoreEntry(entry);

                runtimes[index++] = entry.Runtime;
            }

            _entries.Clear();
            _instanceKeys.Clear();
            _sessionKeys.Clear();
            _dirtyEntries.Clear();
            _polledEntries.Clear();
            Volatile.Write(ref _dirtyOrPolledCount, 0);

            return runtimes;
        }
    }
}
