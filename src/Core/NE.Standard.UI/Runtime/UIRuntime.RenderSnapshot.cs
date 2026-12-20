using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    // How many updates may leave the queue between a page's render and its attach before the attach is sent the whole page again.
    private const int MaxUpdatesPastRender = 4096;

    // How many unattached renders one runtime remembers at once, so concurrent tabs rendering a shared runtime each start from their own render.
    private const int MaxRenderTickets = 4;

    private readonly record struct RenderTicket(string PageId, long Sequence);

    private readonly List<RenderTicket> _renderTickets = [];
    private List<PendingUpdate>? _drainedPastRender;

    /// <inheritdoc />
    public async Task<UIRenderSnapshot> BuildRenderSnapshotAsync(string pageId, IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        ArgumentNullException.ThrowIfNull(bindingIds);

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Queued first, as an attach's snapshot does: a change the render paints is then numbered at or under its sequence, and
            // never sent to the page again.
            DrainControllerChangesNoLock();

            ServerChangeSet values = BuildInitialChangeSetNoLock(bindingIds);
            List<ServerCollectionChangeUIUpdate> collections = BuildInitialCollectionChangesNoLock();

            RecordRenderNoLock(pageId, _updateSequence);

            return new UIRenderSnapshot { Changes = new ServerChangeSet { Updates = [.. values.Updates, .. collections] }, Sequence = _updateSequence };
        }
        finally
        {
            _ = _stateLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<ServerChangeSet> BuildConsistentSnapshotAsync(IReadOnlyCollection<UIBindingId> bindingIds, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentNullException.ThrowIfNull(bindingIds);

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DrainControllerChangesNoLock();

            ServerChangeSet values = BuildInitialChangeSetNoLock(bindingIds);
            List<ServerCollectionChangeUIUpdate> collections = BuildInitialCollectionChangesNoLock();

            return new ServerChangeSet { Updates = [.. values.Updates, .. collections] };
        }
        finally
        {
            _ = _stateLock.Release();
        }
    }

    private void RecordRenderNoLock(string pageId, long sequence)
    {
        var existingIndex = FindRenderTicketIndexNoLock(pageId);

        if (existingIndex >= 0)
            _renderTickets.RemoveAt(existingIndex);
        else if (_renderTickets.Count >= MaxRenderTickets)
            _renderTickets.RemoveAt(0);

        _renderTickets.Add(new RenderTicket(pageId, sequence));
        _drainedPastRender ??= [];
        TrimDrainedPastRenderNoLock();
    }

    private int FindRenderTicketIndexNoLock(string? pageId)
    {
        if (pageId is null)
            return -1;

        for (var i = 0; i < _renderTickets.Count; i++)
        {
            if (string.Equals(_renderTickets[i].PageId, pageId, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private void TrimDrainedPastRenderNoLock()
    {
        if (_renderTickets.Count == 0)
        {
            _drainedPastRender = null;
            return;
        }

        if (_drainedPastRender is not { Count: > 0 } drained)
            return;

        var oldestSequence = _renderTickets[0].Sequence;
        var dropCount = 0;

        while (dropCount < drained.Count && drained[dropCount].Sequence <= oldestSequence)
            dropCount++;

        if (dropCount > 0)
            drained.RemoveRange(0, dropCount);
    }

    /// <summary>
    /// What the page a render of this runtime was read for is sent at its attach, when it presents that render's sequence: every update
    /// queued past it, drained or still waiting. Null for any other attach, which takes the whole snapshot; asked once per render ticket.
    /// </summary>
    private ServerChangeSet? TakeChangesPastRenderNoLock(string instanceId, long? since)
    {
        var ticketIndex = FindRenderTicketIndexNoLock(PageIdOf(instanceId));

        if (ticketIndex < 0)
            return null;

        RenderTicket ticket = _renderTickets[ticketIndex];
        List<PendingUpdate>? drained = _drainedPastRender;

        _renderTickets.RemoveAt(ticketIndex);

        if (since is null || drained is null || since.Value != ticket.Sequence || _pendingFullResync)
        {
            TrimDrainedPastRenderNoLock();
            return null;
        }

        List<ServerUIUpdate> updates = [with(drained.Count + _pendingUpdateCount + 1)];

        AppendPastRender(updates, drained, ticket.Sequence);
        AppendPastRender(updates, _pendingUpdates, ticket.Sequence);

        TrimDrainedPastRenderNoLock();

        var queryDrifted = HasQueryParameterDriftNoLock();

        // The page drops its unsaved-work flag before it applies an attach's answer, as it does for a snapshot.
        if (HoldsUnsavedWork || queryDrifted)
            updates.Add(PageState(queryDrifted));

        // A list filled an Add at a time between the render and the attach goes as one insert, which the page reads as one refill.
        return UIChangeDelivery.MergeRuns(new ServerChangeSet { Updates = [.. updates] }.For(instanceId));
    }

    private string? PageIdOf(string instanceId)
        => _connections.TryGetHandle(instanceId)?.Instance.PageId;

    private static void AppendPastRender(List<ServerUIUpdate> updates, List<PendingUpdate> queued, long renderSequence)
    {
        for (var i = 0; i < queued.Count; i++)
        {
            if (queued[i].Sequence > renderSequence && queued[i].Update is { } update)
                updates.Add(update);
        }
    }

    /// <summary>Keeps what a drain takes from the queue while one or more renders wait for their pages' attaches.</summary>
    private void KeepDrainedPastRenderNoLock()
    {
        if (_renderTickets.Count == 0 || _drainedPastRender is not { } drained || _pendingUpdateCount == 0)
            return;

        while (_renderTickets.Count > 0)
        {
            var oldestSequence = _renderTickets[0].Sequence;
            var added = CountUpdatesPast(_pendingUpdates, oldestSequence);

            if (drained.Count + added <= MaxUpdatesPastRender)
            {
                for (var i = 0; i < _pendingUpdates.Count; i++)
                {
                    if (_pendingUpdates[i].Sequence > oldestSequence && _pendingUpdates[i].Update is not null)
                        drained.Add(_pendingUpdates[i]);
                }

                return;
            }

            _renderTickets.RemoveAt(0);
            TrimDrainedPastRenderNoLock();
        }
    }

    private static int CountUpdatesPast(List<PendingUpdate> queued, long renderSequence)
    {
        var count = 0;

        for (var i = 0; i < queued.Count; i++)
        {
            if (queued[i].Sequence > renderSequence && queued[i].Update is not null)
                count++;
        }

        return count;
    }

    private void ForgetRenderNoLock()
    {
        _renderTickets.Clear();
        _drainedPastRender = null;
    }
}
