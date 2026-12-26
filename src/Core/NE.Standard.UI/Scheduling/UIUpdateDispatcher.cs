using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Scheduling;

/// <summary>Hands a runtime's change sets to the client without making the flush pass wait for the send.</summary>
/// <remarks>
/// One drain per runtime keeps change sets ordered — the flush's for every attached instance, an answer's for its caller
/// (<see cref="EnqueueAnswer"/>) and effects pushed to a page (<see cref="EnqueueResult"/>) alike — so an answer or a push reaches its
/// page after every set drained before it and ahead of every set drained after.
/// A set queued behind another for the same pages joins it, a value it carries replacing an earlier one for the same property, so a
/// slow link takes the latest state rather than every step; a queue still past its bound in sets or in bytes is emptied and the runtime
/// asked for a full resync, since a dropped set would leave the client silently stale.
/// </remarks>
internal sealed partial class UIUpdateDispatcher : IDisposable
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Sending UI changes failed for '{InstanceId}'.")]
        public static partial void SendFailed(ILogger logger, Exception exception, string instanceId);

        [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "A client fell {QueuedCount} change set(s), about {QueuedBytes} bytes, behind; its queue was dropped and the runtime asked for a full resync.")]
        public static partial void QueueOverflowed(ILogger logger, int queuedCount, long queuedBytes);

        [LoggerMessage(EventId = 3, Level = LogLevel.Debug, Message = "Sending UI changes was cancelled for '{InstanceId}'.")]
        public static partial void SendCancelled(ILogger logger, Exception exception, string instanceId);
    }

    private readonly Dictionary<IUIRuntime, RuntimeQueue> _queues = [];
    private readonly Lock _lifecycleSync = new();
    private readonly Lock _sync = new();
    private readonly Func<IUIUpdateSink> _sinkFactory;
    private readonly ILogger _logger;
    private readonly int _maxQueued;
    private readonly long _maxQueuedBytes;
    private readonly long _maxTotalQueuedBytes;
    private readonly TimeSpan _sendTimeout;

    // What every runtime's queue is estimated to weigh, a full resync left out. Guarded by _sync.
    private long _totalQueuedBytes;
    private RuntimeQueue? _freeQueue;
    private readonly CancellationTokenSource _stopping = new();

    // Taken once: a drain already past its check reads it after Dispose, when the source's own Token would throw.
    private readonly CancellationToken _stoppingToken;
    private bool _disposing;
    private bool _disposed;

    private bool IsStopping => Volatile.Read(ref _disposing) || _stoppingToken.IsCancellationRequested;

    /// <summary>A dispatcher bounded by set count alone, whose sends take as long as they take.</summary>
    public UIUpdateDispatcher(Func<IUIUpdateSink> sinkFactory, ILogger logger, int maxQueued)
        : this(sinkFactory, logger, maxQueued, maxQueuedBytes: 0, Timeout.InfiniteTimeSpan)
    {
    }

    /// <summary>
    /// A dispatcher bounded by set count and by estimated bytes per runtime (<paramref name="maxQueuedBytes"/>) and over every runtime
    /// (<paramref name="maxTotalQueuedBytes"/>), zero for none, whose send to one page is given up past <paramref name="sendTimeout"/>
    /// (<see cref="Timeout.InfiniteTimeSpan"/> for none).
    /// </summary>
    public UIUpdateDispatcher(Func<IUIUpdateSink> sinkFactory, ILogger logger, int maxQueued, long maxQueuedBytes, TimeSpan sendTimeout, long maxTotalQueuedBytes = 0)
    {
        ArgumentNullException.ThrowIfNull(sinkFactory);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxQueued);
        ArgumentOutOfRangeException.ThrowIfNegative(maxQueuedBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxTotalQueuedBytes);

        if (sendTimeout <= TimeSpan.Zero && sendTimeout != Timeout.InfiniteTimeSpan)
            throw new ArgumentOutOfRangeException(nameof(sendTimeout), sendTimeout, "A send timeout must be greater than zero, or infinite.");

        _sinkFactory = sinkFactory;
        _logger = logger;
        _maxQueued = maxQueued;
        _maxQueuedBytes = maxQueuedBytes;
        _maxTotalQueuedBytes = maxTotalQueuedBytes;
        _sendTimeout = sendTimeout;
        _stoppingToken = _stopping.Token;
    }

    /// <summary>Queues a change set for the runtime's attached clients and returns; the send happens on its own.</summary>
    public void Enqueue(IUIRuntime runtime, ServerChangeSet changes)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(changes);

        if (IsStopping || runtime.IsStopped)
            return;

        // Taken now rather than at the send: the change set belongs to the clients that were attached when it was made.
        var instanceIds = ResolveAttachedRecipientIds(runtime);

        if (instanceIds.Length == 0)
            return;

        _ = TryQueue(runtime, new QueuedChanges(runtime.Handle, instanceIds, changes, answer: null), whenIdle: true);
    }

    private static string[] ResolveAttachedRecipientIds(IUIRuntime runtime)
    {
        IReadOnlyCollection<string> attached = runtime.AttachedInstanceIds;

        if (attached.Count == 0)
            return [];

        return runtime is UIRuntime && attached is string[] snapshot
            ? snapshot
            : [.. attached];
    }

    /// <summary>
    /// Queues a set behind the runtime's others and starts its drain where none runs; past the bound, drops the queue and the set and
    /// asks for a resync. False only where <paramref name="whenIdle"/> is off and nothing is queued or sending to go behind.
    /// </summary>
    private bool TryQueue(IUIRuntime runtime, QueuedChanges queued, bool whenIdle)
    {
        RuntimeQueue queue;
        var startDrain = false;
        var overflowed = false;
        List<QueuedAnswer>? dropped = null;

        lock (_sync)
        {
            if (IsStopping || runtime.IsStopped)
                return false;

            if (!_queues.TryGetValue(runtime, out RuntimeQueue? held))
            {
                if (!whenIdle)
                    return false;

                held = TakeOrCreateQueueNoLock();
                _queues.Add(runtime, held);
            }
            else if (!whenIdle && !held.Draining)
            {
                return false;
            }

            queue = held;

            if (CanJoinLastNoLock(queue, queued))
            {
                JoinLastNoLock(queue, queued);

                // Past the bound once joined, the queue overflows as it would have taking the set apart: the join goes with it.
                if (!IsOverNoLock(queue))
                    return true;

                dropped = OverflowNoLock(runtime, queue, refused: null);
                overflowed = true;
            }
            else if (queued.Sets > 0 && IsFullNoLock(queue, queued.BoundBytes))
            {
                dropped = OverflowNoLock(runtime, queue, queued);
                overflowed = true;
            }
            else
            {
                EnqueuePendingNoLock(queue, queued);

                // Raised only here, lowered only by the leaving drain: writing it unconditionally would let a still-running drain
                // get cleared and a second one start beside it — the exact out-of-order delivery this queue prevents.
                startDrain = !queue.Draining;

                if (startDrain)
                    queue.Draining = true;
            }
        }

        Release(dropped);

        if (overflowed)
            RequestFullResyncSafe(runtime);

        if (startDrain)
            _ = Task.Run(() => DrainAsync(runtime, queue), CancellationToken.None);

        return true;
    }

    private RuntimeQueue TakeOrCreateQueueNoLock()
    {
        if (_freeQueue is { } free)
        {
            _freeQueue = null;
            return free;
        }

        return new RuntimeQueue();
    }

    /// <summary>
    /// Whether a flush set may join the last one queued: both for the same pages under the same handle, neither a resync. Sent back to
    /// back they are one set anyway, and joined, a value replaces an earlier one for its property.
    /// </summary>
    /// <remarks>Never across an answer, which marks its place among the sets; never into the set already sending, which left the queue.</remarks>
    private static bool CanJoinLastNoLock(RuntimeQueue queue, QueuedChanges queued)
        => queue.Last is { } last
        && last.Answer is null
        && queued.Answer is null
        && ReferenceEquals(last.Handle, queued.Handle)
        && !last.HasFullResync
        && !queued.HasFullResync
        && SameInstances(last.InstanceIds, queued.InstanceIds);

    private static bool SameInstances(string[] first, string[] second)
    {
        if (first.Length != second.Length)
            return false;

        for (var i = 0; i < first.Length; i++)
        {
            if (Array.IndexOf(second, first[i]) < 0)
                return false;
        }

        return true;
    }

    /// <summary>Joins the set into the last one queued, in the set's own length, and counts it.</summary>
    private void JoinLastNoLock(RuntimeQueue queue, QueuedChanges queued)
    {
        QueuedChanges last = queue.Last!;
        var before = last.Bytes;

        last.Join(queued);

        queue.Bytes += last.Bytes - before;
        queue.Sets += queued.Sets;
        _totalQueuedBytes += last.Bytes - before;
    }

    /// <summary>
    /// Whether a queue a set just joined is past its bound: in estimated bytes where there is one; else in sets, joined ones counted, so
    /// a set of ever new properties joining every flush cannot grow without end. Past the bound over every runtime, too.
    /// </summary>
    private bool IsOverNoLock(RuntimeQueue queue)
        => (_maxQueuedBytes > 0 ? queue.Bytes > _maxQueuedBytes : queue.Sets > _maxQueued) || IsPastTotalNoLock(0);

    /// <summary>
    /// Whether <paramref name="adding"/> more bytes take every runtime's queues past their bound together: the runtime whose set crosses it
    /// drops its own queue, as past its own bound, so many slow pages cannot hold the process's memory between them.
    /// </summary>
    private bool IsPastTotalNoLock(long adding)
        => _maxTotalQueuedBytes > 0 && _totalQueuedBytes + adding > _maxTotalQueuedBytes;

    /// <summary>
    /// Empties a queue past its bound for a full resync; answers what waited for the sets dropped, the refused set's own among them.
    /// </summary>
    private List<QueuedAnswer>? OverflowNoLock(IUIRuntime runtime, RuntimeQueue queue, QueuedChanges? refused)
    {
        Log.QueueOverflowed(_logger, queue.Sets, queue.Bytes);

        List<QueuedAnswer>? dropped = DropPendingNoLock(queue);

        refused?.CollectWaiting(ref dropped);

        if (!queue.Draining && queue.PendingCount == 0)
            RecycleQueueIfRemovedNoLock(runtime, queue);

        return dropped;
    }

    /// <summary>Drops the sets still queued, answering what waited for them: a resync or a stop is what follows them; null for none.</summary>
    private List<QueuedAnswer>? DropPendingNoLock(RuntimeQueue queue)
    {
        List<QueuedAnswer>? dropped = null;

        while (queue.TryDequeue(out QueuedChanges? queued))
            queued.CollectWaiting(ref dropped);

        _totalQueuedBytes -= queue.Bytes;
        queue.Last = null;
        queue.Bytes = 0;
        queue.Sets = 0;

        return dropped;
    }

    private void RecycleQueueIfRemovedNoLock(IUIRuntime runtime, RuntimeQueue queue)
    {
        if (_queues.TryGetValue(runtime, out RuntimeQueue? held) && ReferenceEquals(held, queue))
        {
            _ = _queues.Remove(runtime);
            _freeQueue ??= queue;
        }
    }

    /// <summary>
    /// Whether one more set would take the queue past its bound in sets, or in estimated bytes; a queue holding nothing yet takes a set of
    /// any size, or one large set would be dropped for good. Without a byte bound the sets joined count too (<see cref="IsOverNoLock"/>).
    /// A full resync weighs nothing here (<see cref="QueuedChanges.BoundBytes"/>).
    /// </summary>
    /// <remarks>
    /// The bound over every runtime holds for an empty queue too: the other runtimes' queues fill it, and the set dropped for it comes
    /// back as a resync, which weighs nothing.
    /// </remarks>
    private bool IsFullNoLock(RuntimeQueue queue, long bytes)
        => (_maxQueuedBytes > 0 ? queue.PendingCount : queue.Sets) >= _maxQueued
        || (queue.PendingCount > 0 && _maxQueuedBytes > 0 && queue.Bytes + bytes > _maxQueuedBytes)
        || IsPastTotalNoLock(bytes);

    private void EnqueuePendingNoLock(RuntimeQueue queue, QueuedChanges queued)
    {
        queue.Enqueue(queued);
        queue.Last = queued;
        queue.Bytes += queued.BoundBytes;
        queue.Sets += queued.Sets;
        _totalQueuedBytes += queued.BoundBytes;
    }

    /// <summary>Lets the answers dropped go, outside the lock.</summary>
    private static void Release(List<QueuedAnswer>? dropped)
    {
        if (dropped is null)
            return;

        for (var i = 0; i < dropped.Count; i++)
            dropped[i].Release();
    }

    private static void RequestFullResyncSafe(IUIRuntime runtime)
    {
        try
        {
            if (!runtime.IsStopped)
                runtime.RequestFullResync();
        }
        catch (ObjectDisposedException)
        {
            // A runtime disposed concurrently after leaving the queue lock needs no resync.
        }
    }

    private async Task DrainAsync(IUIRuntime runtime, RuntimeQueue queue)
    {
        while (TryTakeNext(runtime, queue, out QueuedChanges? next))
        {
            var delivered = false;

            try
            {
                // Out of the lock: once taken, nothing joins it any more.
                ServerChangeSet changes = next.TakeChanges();

                if (next.Result is { } result)
                {
                    await SendResultAsync(next.Handle, result).ConfigureAwait(false);
                }
                else if (!changes.IsEmpty)
                {
                    // An empty answer only waited its turn.
                    IUIUpdateSink sink = _sinkFactory();

                    await UIChangeDelivery
                        .SendAsync(sink, runtime, next.Handle, next.InstanceIds, changes, _sendTimeout, _stoppingToken)
                        .ConfigureAwait(false);
                }

                delivered = true;
            }
            catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
            {
                lock (_sync)
                    queue.Draining = false;

                List<QueuedAnswer>? given = null;
                next.CollectWaiting(ref given);
                Release(given);

                return;
            }
            catch (OperationCanceledException exception)
            {
                // A send cancelled while the dispatcher is not stopping — a page leaving mid-write or a send past its timeout — is not an
                // error to alarm the host with; the delivery asked for the resync that brings any remaining page back, and a push's caller
                // is still told its send did not complete.
                Log.SendCancelled(_logger, exception, next.Handle.Instance.Id);

                if (next.Result is not null)
                    next.Answer!.Fail(exception);
            }
            catch (Exception exception)
            {
                // The queue keeps going: one client's failed send is not a reason to stop the ones behind it. The delivery sent the
                // others theirs and asked for the resync that brings the failed one back; a push's caller is told its send failed.
                Log.SendFailed(_logger, exception, next.Handle.Instance.Id);

                if (next.Result is not null)
                    next.Answer!.Fail(exception);
            }

            // Before the next set is taken, so what the answer marks holds for every set behind it; a failed send leaves its mark unrun.
            if (delivered)
                InvokeQueuedSent(next);
            else
                next.Release();
        }
    }

    /// <summary>
    /// Takes the next set to send; with none left, or the runtime or the dispatcher stopping, lets go of the queue and of every answer
    /// still in it, and answers false.
    /// </summary>
    private bool TryTakeNext(IUIRuntime runtime, RuntimeQueue queue, [NotNullWhen(true)] out QueuedChanges? next)
    {
        List<QueuedAnswer>? dropped;

        lock (_sync)
        {
            if (!IsStopping && !runtime.IsStopped && queue.TryDequeue(out QueuedChanges? queued))
            {
                next = queued;
                queue.Sending = next;
                queue.Bytes -= next.BoundBytes;
                queue.Sets -= next.Sets;
                _totalQueuedBytes -= next.BoundBytes;

                // Sending now, it takes no more joins.
                if (ReferenceEquals(queue.Last, next))
                    queue.Last = null;

                return true;
            }

            // A queue leaves the map only here, under the same lock enqueue takes: a gone runtime holds no entry, and a stopped
            // runtime's leftovers are nobody's to send.
            dropped = DropPendingNoLock(queue);
            queue.Draining = false;
            queue.Sending = null;
            RecycleQueueIfRemovedNoLock(runtime, queue);
        }

        Release(dropped);

        next = null;
        return false;
    }

    /// <summary>Sends effects pushed to one page, given up past the send timeout as a set's send is.</summary>
    private async Task SendResultAsync(UIHandle page, UICommandExecutionResult result)
    {
        using CancellationTokenSource? limit = _sendTimeout == Timeout.InfiniteTimeSpan ? null : CancellationTokenSource.CreateLinkedTokenSource(_stoppingToken);

        limit?.CancelAfter(_sendTimeout);

        await _sinkFactory().SendCommandResultAsync(page, result, limit?.Token ?? _stoppingToken).ConfigureAwait(false);
    }

    private void InvokeQueuedSent(QueuedChanges next)
    {
        if (next.Answer is { HasSentCallback: true } answer && !IsStopping)
        {
            lock (_lifecycleSync)
            {
                if (!IsStopping && !answer.Done.IsCompleted)
                    answer.InvokeSentCallback();
            }
        }

        next.Release();
    }

    /// <summary>Queues <paramref name="changes"/> for attached clients and returns a task that completes when sent or dropped, or <see langword="null"/> when nothing was queued.</summary>
    public Task? EnqueueAwaited(IUIRuntime runtime, ServerChangeSet changes)
        => TryBeginAwaitedFlush(runtime, changes, out InlineDispatch dispatch)
            ? CompleteInlineAsync(runtime, dispatch, CancellationToken.None)
            : null;

    /// <summary>
    /// Claims an inline flush send when the runtime's queue is idle, or queues an awaited flush behind an active drain, under the runtime state lock.
    /// </summary>
    internal bool TryBeginAwaitedFlush(IUIRuntime runtime, ServerChangeSet changes, out InlineDispatch dispatch)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(changes);

        dispatch = default;

        if (IsStopping || runtime.IsStopped || changes.IsEmpty)
            return false;

        var recipientIds = ResolveAttachedRecipientIds(runtime);

        if (recipientIds.Length == 0)
            return false;

        var singleInstanceId = recipientIds.Length == 1 ? recipientIds[0] : null;
        var idleOverflow = false;
        var overflowed = false;
        List<QueuedAnswer>? dropped = null;
        QueuedAnswer? waiter = null;

        lock (_sync)
        {
            if (IsStopping || runtime.IsStopped)
                return false;

            if (!_queues.TryGetValue(runtime, out RuntimeQueue? held) || !held.Draining)
            {
                if (TryOverflowIdleTotalBytesNoLock(runtime, held, changes))
                {
                    idleOverflow = true;
                }
                else
                {
                    held ??= AddQueueNoLock(runtime);
                    held.Draining = true;
                    dispatch = new InlineDispatch(held, singleInstanceId, recipientIds, changes, Sent: null, Queued: null);
                    return true;
                }
            }
            else
            {
                QueuedChanges queued = new(runtime.Handle, recipientIds, changes, answer: null);
                waiter = queued.AddWaiter();

                if (CanJoinLastNoLock(held, queued))
                {
                    JoinLastNoLock(held, queued);

                    if (IsOverNoLock(held))
                    {
                        dropped = OverflowNoLock(runtime, held, refused: null);
                        overflowed = true;
                    }
                }
                else if (queued.Sets > 0 && IsFullNoLock(held, queued.BoundBytes))
                {
                    dropped = OverflowNoLock(runtime, held, queued);
                    overflowed = true;
                }
                else
                {
                    EnqueuePendingNoLock(held, queued);
                }
            }
        }

        if (idleOverflow)
        {
            RequestFullResyncSafe(runtime);
            return true;
        }

        Release(dropped);

        if (overflowed)
            RequestFullResyncSafe(runtime);

        dispatch = new InlineDispatch(Queue: null, SingleInstanceId: null, RecipientIds: null, Changes: null, Sent: null, waiter!.Done);
        return true;
    }

    private bool TryOverflowIdleTotalBytesNoLock(IUIRuntime runtime, RuntimeQueue? held, ServerChangeSet changes)
    {
        if (_maxTotalQueuedBytes <= 0)
            return false;

        var boundBytes = UIChangeDelivery.IsFullResync(changes) ? 0 : UIQueuedChangesJoin.EstimateBytes(changes);

        if (!IsPastTotalNoLock(boundBytes))
            return false;

        Log.QueueOverflowed(_logger, 0, 0);

        if (held is not null && !held.Draining && held.PendingCount == 0)
            RecycleQueueIfRemovedNoLock(runtime, held);

        return true;
    }

    private RuntimeQueue AddQueueNoLock(IUIRuntime runtime)
    {
        RuntimeQueue created = TakeOrCreateQueueNoLock();
        _queues.Add(runtime, created);
        return created;
    }

    /// <summary>Drains a claimed inline send outside the runtime state lock, or waits for one queued behind an active drain.</summary>
    internal Task CompleteInlineAsync(IUIRuntime runtime, InlineDispatch dispatch, CancellationToken cancellationToken)
    {
        if (dispatch.Queued is { } queued)
            return queued.IsCompletedSuccessfully && !cancellationToken.IsCancellationRequested ? Task.CompletedTask : queued.WaitAsync(cancellationToken);

        if (dispatch.Queue is not { } queue)
            return Task.CompletedTask;

        if (IsStopping || runtime.IsStopped)
        {
            FinishInlineQueue(runtime, queue, allowHandOff: false);
            return cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            _ = Task.Run(() => DrainClaimedInlineOnBackgroundAsync(runtime, queue, dispatch.SingleInstanceId, dispatch.RecipientIds!, dispatch.Changes!, dispatch.Sent), CancellationToken.None);
            return Task.FromCanceled(cancellationToken);
        }

        Task sendTask = StartInlineSend(runtime, dispatch.SingleInstanceId, dispatch.RecipientIds!, dispatch.Changes!);

        if (sendTask.IsCompletedSuccessfully)
        {
            InvokeSent(dispatch.Sent);

            FinishInlineQueue(runtime, queue, allowHandOff: true);
            return cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
        }

        return AwaitInlineSendAsync(runtime, queue, sendTask, dispatch.Sent, cancellationToken);
    }

    private Task StartInlineSend(IUIRuntime runtime, string? singleInstanceId, IReadOnlyCollection<string> recipientIds, ServerChangeSet changes)
    {
        try
        {
            IUIUpdateSink sink = _sinkFactory();
            return singleInstanceId is not null
                ? UIChangeDelivery.SendSingleAsync(sink, runtime, runtime.Handle, singleInstanceId, recipientIds, changes, _sendTimeout, _stoppingToken)
                : UIChangeDelivery.SendAsync(sink, runtime, runtime.Handle, recipientIds, changes, _sendTimeout, _stoppingToken);
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    private Task DrainClaimedInlineOnBackgroundAsync(IUIRuntime runtime, RuntimeQueue queue, string? singleInstanceId, IReadOnlyCollection<string> recipientIds, ServerChangeSet changes, Action? sent)
    {
        if (IsStopping || runtime.IsStopped)
        {
            FinishInlineQueue(runtime, queue, allowHandOff: false);
            return Task.CompletedTask;
        }

        Task sendTask = StartInlineSend(runtime, singleInstanceId, recipientIds, changes);
        return CompleteInlineDeliveryAsync(runtime, queue, sendTask, sent);
    }

    private async Task AwaitInlineSendAsync(IUIRuntime runtime, RuntimeQueue queue, Task sendTask, Action? sent, CancellationToken cancellationToken)
    {
        if (!sendTask.IsCompleted && cancellationToken.CanBeCanceled && !_stoppingToken.IsCancellationRequested)
        {
            using CancellationTokenSource race = CancellationTokenSource.CreateLinkedTokenSource(_stoppingToken, cancellationToken);

            try
            {
                await sendTask.WaitAsync(race.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
            {
                UIChangeDelivery.Observe(sendTask);
                FinishInlineQueue(runtime, queue, allowHandOff: false);
                cancellationToken.ThrowIfCancellationRequested();
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested && !sendTask.IsCompleted)
            {
                _ = Task.Run(() => CompleteInlineDeliveryAsync(runtime, queue, sendTask, sent), CancellationToken.None);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await CompleteInlineDeliveryAsync(runtime, queue, sendTask, sent).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException exception)
            {
                Log.SendCancelled(_logger, exception, runtime.Handle.Instance.Id);
                FinishInlineQueue(runtime, queue, allowHandOff: true);
                return;
            }
            catch (Exception exception)
            {
                Log.SendFailed(_logger, exception, runtime.Handle.Instance.Id);
                FinishInlineQueue(runtime, queue, allowHandOff: true);
                return;
            }

            InvokeSent(sent);

            FinishInlineQueue(runtime, queue, allowHandOff: true);
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }

        await CompleteInlineDeliveryAsync(runtime, queue, sendTask, sent).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task CompleteInlineDeliveryAsync(IUIRuntime runtime, RuntimeQueue queue, Task sendTask, Action? sent)
    {
        var delivered = false;

        try
        {
            await sendTask.WaitAsync(_stoppingToken).ConfigureAwait(false);
            delivered = true;
        }
        catch (OperationCanceledException) when (_stoppingToken.IsCancellationRequested)
        {
            UIChangeDelivery.Observe(sendTask);
            FinishInlineQueue(runtime, queue, allowHandOff: false);
            return;
        }
        catch (OperationCanceledException exception)
        {
            Log.SendCancelled(_logger, exception, runtime.Handle.Instance.Id);
        }
        catch (Exception exception)
        {
            Log.SendFailed(_logger, exception, runtime.Handle.Instance.Id);
        }

        if (delivered)
            InvokeSent(sent);

        FinishInlineQueue(runtime, queue, allowHandOff: true);
    }

    private void InvokeSent(Action? sent)
    {
        if (sent is null || IsStopping)
            return;

        lock (_lifecycleSync)
        {
            if (!IsStopping)
                sent();
        }
    }

    private void FinishInlineQueue(IUIRuntime runtime, RuntimeQueue queue, bool allowHandOff)
    {
        List<QueuedAnswer>? dropped = null;
        var handOff = false;

        lock (_sync)
        {
            if (allowHandOff && queue.PendingCount > 0 && !IsStopping && !runtime.IsStopped)
            {
                handOff = true;
            }
            else
            {
                dropped = DropPendingNoLock(queue);
                queue.Draining = false;
                queue.Sending = null;
                RecycleQueueIfRemovedNoLock(runtime, queue);
            }
        }

        Release(dropped);

        if (handOff)
            _ = Task.Run(() => DrainAsync(runtime, queue), CancellationToken.None);
    }

    /// <summary>Queues one caller's answer behind prior runtime sets and returns a task that completes when sent or dropped, or <see langword="null"/> when idle.</summary>
    /// <remarks>Called under the runtime state lock that captured <paramref name="changes"/>, running <paramref name="sent"/> once delivered before any subsequent set.</remarks>
    public Task? EnqueueAnswer(IUIRuntime runtime, string instanceId, ServerChangeSet changes, Action? sent)
        => TryBeginAnswer(runtime, instanceId, changes, sent, out InlineDispatch dispatch)
            ? CompleteInlineAsync(runtime, dispatch, CancellationToken.None)
            : null;

    /// <summary>
    /// Claims an inline answer send when the runtime's queue is idle, or queues behind an active drain, under the runtime state lock.
    /// Returns <see langword="false"/> when stopped or when idle with nothing to send.
    /// </summary>
    internal bool TryBeginAnswer(IUIRuntime runtime, string instanceId, ServerChangeSet changes, Action? sent, out InlineDispatch dispatch)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(changes);

        dispatch = default;

        if (IsStopping || runtime.IsStopped)
            return false;

        var recipientIds = ResolveSingleRecipientIds(runtime, instanceId);
        var idleOverflow = false;
        var overflowed = false;
        List<QueuedAnswer>? dropped = null;
        QueuedAnswer? queuedAnswer = null;

        lock (_sync)
        {
            if (IsStopping || runtime.IsStopped)
                return false;

            if (!_queues.TryGetValue(runtime, out RuntimeQueue? held) || !held.Draining)
            {
                if (changes.IsEmpty)
                    return false;

                if (TryOverflowIdleTotalBytesNoLock(runtime, held, changes))
                {
                    idleOverflow = true;
                }
                else
                {
                    held ??= AddQueueNoLock(runtime);
                    held.Draining = true;
                    dispatch = new InlineDispatch(held, instanceId, recipientIds, changes, sent, Queued: null);
                    return true;
                }
            }
            else
            {
                queuedAnswer = new QueuedAnswer(sent);
                QueuedChanges queued = new(runtime.Handle, recipientIds, changes, queuedAnswer);

                if (queued.Sets > 0 && IsFullNoLock(held, queued.BoundBytes))
                {
                    dropped = OverflowNoLock(runtime, held, queued);
                    overflowed = true;
                }
                else
                {
                    EnqueuePendingNoLock(held, queued);
                }
            }
        }

        if (idleOverflow)
        {
            RequestFullResyncSafe(runtime);
            return true;
        }

        Release(dropped);

        if (overflowed)
            RequestFullResyncSafe(runtime);

        dispatch = new InlineDispatch(Queue: null, SingleInstanceId: null, RecipientIds: null, Changes: null, Sent: null, queuedAnswer!.Done);
        return true;
    }

    private static string[] ResolveSingleRecipientIds(IUIRuntime runtime, string instanceId)
        => runtime is UIRuntime
            && runtime.AttachedInstanceIds is string[] { Length: 1 } snapshot
            && string.Equals(snapshot[0], instanceId, StringComparison.Ordinal)
            ? snapshot
            : [instanceId];

    /// <summary>Queues an out-of-band command result for <paramref name="page"/> behind prior runtime sets, returning its completion task or <see langword="null"/> when stopped.</summary>
    public Task? EnqueueResult(IUIRuntime runtime, UIHandle page, UICommandExecutionResult result)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(result);

        if (IsStopping || runtime.IsStopped)
            return null;

        QueuedAnswer answer = new(sent: null);

        return TryQueue(runtime, new QueuedChanges(page, [page.Instance.Id], ServerChangeSet.Empty, answer, result), whenIdle: true) ? answer.Done : null;
    }

    /// <summary>How many change sets wait in every queue together, for the host's meter: a client falling behind shows here first.</summary>
    internal int PendingCount
    {
        get
        {
            var pending = 0;

            lock (_sync)
            {
                foreach (RuntimeQueue queue in _queues.Values)
                    pending += queue.PendingCount;
            }

            return pending;
        }
    }

    /// <summary>How many runtimes hold a queue right now.</summary>
    internal int QueueCount
    {
        get
        {
            lock (_sync)
                return _queues.Count;
        }
    }

    public void Dispose()
    {
        Volatile.Write(ref _disposing, true);

        // Idempotent and serialized against in-flight `Sent` callbacks so no new watermark starts once `Dispose()` is entered
        // and no already-running watermark remains active once `Dispose()` returns.
        lock (_lifecycleSync)
        {
            if (_disposed)
                return;

            _disposed = true;
            _stopping.Cancel();

            List<QueuedAnswer>? dropped = null;

            lock (_sync)
            {
                foreach (RuntimeQueue queue in _queues.Values)
                {
                    if (DropPendingNoLock(queue) is { } pending)
                        (dropped ??= []).AddRange(pending);

                    // A send still under way may never end now: nothing waits for it.
                    queue.Sending?.CollectWaiting(ref dropped);
                }

                _queues.Clear();
                _freeQueue = null;
            }

            Release(dropped);
            _stopping.Dispose();
        }
    }

    internal readonly record struct InlineDispatch(RuntimeQueue? Queue, string? SingleInstanceId, IReadOnlyCollection<string>? RecipientIds, ServerChangeSet? Changes, Action? Sent, Task? Queued)
    {
        public bool HasWork => Queue is not null || Queued is not null;
    }

    internal sealed class RuntimeQueue
    {
        private Queue<QueuedChanges>? _pending;

        public int PendingCount => _pending?.Count ?? 0;

        // The set queued last, which a flush set for the same pages may still join; null once it is sending.
        public QueuedChanges? Last { get; set; }

        // What the queued sets are estimated to weigh on the wire, a full resync left out (QueuedChanges.BoundBytes).
        public long Bytes { get; set; }

        // How many sets the queue took, those joined into another counted.
        public int Sets { get; set; }

        public bool Draining { get; set; }

        // The set whose send is under way, what waits for it let go at a stop, which a send may never come back from.
        public QueuedChanges? Sending { get; set; }

        public void Enqueue(QueuedChanges queued)
            => (_pending ??= new Queue<QueuedChanges>()).Enqueue(queued);

        public bool TryDequeue([NotNullWhen(true)] out QueuedChanges? queued)
        {
            if (_pending is { Count: > 0 } pending)
            {
                queued = pending.Dequeue();
                return true;
            }

            queued = null;
            return false;
        }
    }

    /// <summary>
    /// One set waiting in a queue; a later flush set for the same pages may join it while it waits. Made outside the lock, so its
    /// estimate and its resync check are read before the lock is taken.
    /// </summary>
    internal sealed class QueuedChanges(UIHandle handle, string[] instanceIds, ServerChangeSet changes, QueuedAnswer? answer, UICommandExecutionResult? result = null)
    {
        private ServerChangeSet? _changes = changes;
        private UIQueuedChangesJoin? _join;

        // Explicit flushes waiting for this set's send, its own or one joined into it; added to only while it is queued.
        private List<QueuedAnswer>? _waiters;

        public UIHandle Handle { get; } = handle;

        public string[] InstanceIds { get; } = instanceIds;

        public QueuedAnswer? Answer { get; } = answer;

        /// <summary>Effects pushed to the one page <see cref="Handle"/> names, sent on the command-result channel; null for a change set.</summary>
        public UICommandExecutionResult? Result { get; } = result;

        public bool HasFullResync { get; } = UIChangeDelivery.IsFullResync(changes);

        public long Bytes { get; private set; } = UIQueuedChangesJoin.EstimateBytes(changes);

        /// <summary>
        /// What the set weighs against the byte bound: nothing for a full resync. Dropped, it is only built again at the next flush and
        /// dropped again by the next set behind the send under way — a whole snapshot every flush for nothing.
        /// </summary>
        public long BoundBytes => HasFullResync ? 0 : Bytes;

        /// <summary>How many sets this one holds: itself and those joined into it; none for an empty answer barrier.</summary>
        public int Sets { get; private set; } = changes.IsEmpty && result is null ? 0 : 1;

        /// <summary>Joins a later set, in that set's length; under the dispatcher's lock, while this one waits.</summary>
        public void Join(QueuedChanges later)
        {
            if (_join is null)
            {
                _join = new UIQueuedChangesJoin(_changes!);
                _changes = null;
            }

            _join.Add(later.TakeChanges());

            Bytes = _join.Bytes;
            Sets += later.Sets;

            if (later._waiters is { } waiters)
                (_waiters ??= []).AddRange(waiters);
        }

        /// <summary>A wait for this set's send, let go once it is sent or dropped; taken before the set is queued.</summary>
        public QueuedAnswer AddWaiter()
        {
            QueuedAnswer waiter = new(sent: null);

            (_waiters ??= []).Add(waiter);

            return waiter;
        }

        /// <summary>Adds what waits for this set — its answer, then its waiters — to <paramref name="into"/>, for a drop or a stop.</summary>
        public void CollectWaiting(ref List<QueuedAnswer>? into)
        {
            if (Answer is not null)
                (into ??= []).Add(Answer);

            if (_waiters is not null)
                (into ??= []).AddRange(_waiters);
        }

        /// <summary>The send completed or failed: lets its answer and waits go.</summary>
        public void Release()
        {
            Answer?.Release();

            if (_waiters is null)
                return;

            for (var i = 0; i < _waiters.Count; i++)
                _waiters[i].Release();
        }

        /// <summary>The set to send: as queued where nothing joined it, else the joined one, built now.</summary>
        public ServerChangeSet TakeChanges()
            => _changes ?? _join!.Build();
    }

    /// <summary>An answer waiting for its turn among the sends: what it runs once it is sent, then its wait let go.</summary>
    internal sealed class QueuedAnswer(Action? sent)
    {
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasSentCallback => sent is not null;

        public Task Done => _done.Task;

        /// <summary>Runs the sent callback while holding the dispatcher's lifecycle gate.</summary>
        public void InvokeSentCallback()
            => sent?.Invoke();

        /// <summary>Completes the wait once delivered, dropped, or given up at a stop.</summary>
        public void Release()
            => _ = _done.TrySetResult();

        /// <summary>Its send failed: its wait ends with the failure, and nothing is run.</summary>
        public void Fail(Exception exception)
            => _ = _done.TrySetException(exception);
    }
}
