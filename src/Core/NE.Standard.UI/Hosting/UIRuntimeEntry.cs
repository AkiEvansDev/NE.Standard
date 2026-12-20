using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Runtime;

namespace NE.Standard.UI.Hosting;

internal sealed class UIRuntimeEntry
{
    private readonly HashSet<string> _connectionIds = [with(StringComparer.Ordinal)];
    private readonly TaskCompletionSource _initialization = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _lastSessionActivityPersistTicksUtc;
    private int _dirtySignaled;

    public UIRuntimeEntry(IUIRuntime runtime, UIFlushOptions flush)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        flush.Validate();

        Runtime = runtime;
        Flush = flush;
    }

    public IUIRuntime Runtime { get; }
    public UIFlushOptions Flush { get; }

    /// <summary>
    /// Names this runtime among every one built, in this process or another, so a page can tell the runtime it held from one built
    /// since; random rather than counted, since a restarted process counts again from the start.
    /// </summary>
    public string Id { get; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Completes once the creating attach has initialized and started the runtime.
    /// </summary>
    public Task Initialization => _initialization.Task;

    public void MarkInitialized()
        => _initialization.TrySetResult();

    public void MarkInitializationFailed(Exception error)
        => _initialization.TrySetException(error);

    public int ConnectionCount => _connectionIds.Count;
    public string[] InstanceIds => [.. _connectionIds];
    public DateTime LastSeenAtUtc { get; private set; }
    public DateTime LastFlushedAtUtc { get; private set; }
    public DateTime? DisconnectedAtUtc { get; private set; }

    public bool IsConnected => _connectionIds.Count > 0;

    /// <summary>
    /// Whether a real tab has ever presented this runtime, as opposed to the render that built it.
    /// </summary>
    public bool IsAdopted { get; private set; }

    /// <summary>Gets or sets whether the entry currently stands in <see cref="UIRuntimeStore"/>.</summary>
    public bool IsRegistered { get; set; }

    // Full fences on both sides so clearing the signal and reading HasPendingWork cannot pass a write's pending mark and claim.
    public bool TryClaimDirtySignal()
        => Interlocked.CompareExchange(ref _dirtySignaled, 1, 0) == 0;

    public void ClearDirtySignal()
        => _ = Interlocked.Exchange(ref _dirtySignaled, 0);

    public void MarkAdopted()
        => IsAdopted = true;

    public bool HasInstance(string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        return _connectionIds.Contains(connectionId);
    }

    public bool Attach(string connectionId, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        var added = _connectionIds.Add(connectionId);

        LastSeenAtUtc = utcNow;
        DisconnectedAtUtc = null;

        return added;
    }

    public void MarkFlushed(DateTime utcNow)
    {
        LastFlushedAtUtc = utcNow;
        LastSeenAtUtc = utcNow;
    }

    public bool Detach(string connectionId, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        if (!_connectionIds.Remove(connectionId))
            return false;

        LastSeenAtUtc = utcNow;

        if (_connectionIds.Count == 0)
            DisconnectedAtUtc = utcNow;

        return true;
    }

    public DateTime NextFlushAtUtc
        => LastFlushedAtUtc == default ? DateTime.MinValue : LastFlushedAtUtc + Flush.Interval;

    // Deliberately not gated on IsConnected: a disconnected runtime's pending updates still need draining.
    public bool ShouldFlush(DateTime utcNow)
        => Flush.Interval != Timeout.InfiniteTimeSpan && (LastFlushedAtUtc == default || LastFlushedAtUtc + Flush.Interval <= utcNow);

    /// <summary>Whether every tab left this entry longer ago than its retention — the short one until a page has presented it.</summary>
    public bool IsPastRetention(DateTime utcNow, TimeSpan retention, TimeSpan unclaimedRetention)
        => DisconnectedAtUtc is DateTime disconnectedAt && disconnectedAt + (IsAdopted ? retention : unclaimedRetention) <= utcNow;

    /// <summary>
    /// Claims the right to refresh the session's last-seen time now, throttled so hub traffic does not turn into
    /// a session-store write per message.
    /// </summary>
    public bool ShouldPersistSessionActivity(DateTime utcNow, TimeSpan throttle)
    {
        var previousTicks = Interlocked.Read(ref _lastSessionActivityPersistTicksUtc);

        if (utcNow.Ticks - previousTicks < throttle.Ticks)
            return false;

        return Interlocked.CompareExchange(ref _lastSessionActivityPersistTicksUtc, utcNow.Ticks, previousTicks) == previousTicks;
    }
}
