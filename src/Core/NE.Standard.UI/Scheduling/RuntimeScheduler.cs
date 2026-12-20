using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace NE.Standard.UI.Scheduling;

internal sealed partial class RuntimeScheduler : IAsyncDisposable, IDisposable
{
    private static partial class Log
    {
        [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "UI runtime scheduler loop failed.")]
        public static partial void RuntimeSchedulerLoopFailed(ILogger logger, Exception exception);

        [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "UI runtime scheduled task '{TaskType}' failed.")]
        public static partial void RuntimeScheduledTaskFailed(ILogger logger, Exception exception, string taskType);
    }

    private sealed class Entry
    {
        public required RuntimeScheduledTask Task { get; init; }
        public required DateTime NextRunUtc { get; set; }

        /// <summary>The pass still in flight, so a slow one is skipped rather than run twice over itself.</summary>
        public Task? Running { get; set; }
    }

    /// <summary>
    /// Holds the cancellation source alive until the scheduler itself, its loop and every started task pass have exited.
    /// </summary>
    private sealed class RunState : IDisposable
    {
        private int _activePasses = 1;
        private int _wakeSignaled;

        public CancellationTokenSource Stop { get; } = new();

        public SemaphoreSlim Wake { get; } = new(0);

        public void EnterPass()
            => _ = Interlocked.Increment(ref _activePasses);

        public void SignalWake()
        {
            if (Interlocked.CompareExchange(ref _wakeSignaled, 1, 0) == 0)
                _ = Wake.Release();
        }

        public void ConsumeWakeIfSignaled()
        {
            if (Wake.Wait(0))
                Volatile.Write(ref _wakeSignaled, 0);
        }

        public async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            if (await Wake.WaitAsync(delay, cancellationToken).ConfigureAwait(false))
                Volatile.Write(ref _wakeSignaled, 0);
        }

        public void Dispose()
        {
            if (Interlocked.Decrement(ref _activePasses) == 0)
            {
                Stop.Dispose();
                Wake.Dispose();
            }
        }
    }

    private readonly Lock _sync = new();
    private readonly List<Entry> _entries = [];
    private readonly ILogger _logger;

    private RunState? _state;
    private Task? _loop;
    private bool _disposed;

    public RuntimeScheduler(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public void Add(RuntimeScheduledTask task)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(task);

        lock (_sync)
        {
            _entries.Add(new Entry
            {
                Task = task,
                NextRunUtc = DateTime.UtcNow + task.Options.Interval
            });
        }
    }

    /// <summary>Moves <paramref name="task"/>'s next run up to <paramref name="dueUtc"/> when currently scheduled later, waking the loop if needed.</summary>
    public void ScheduleAtMost(RuntimeScheduledTask task, DateTime dueUtc)
    {
        ArgumentNullException.ThrowIfNull(task);

        RunState? wakeState = null;

        lock (_sync)
        {
            if (_disposed || _entries.Count == 0)
                return;

            DateTime earliest = _entries[0].NextRunUtc;
            Entry? target = null;

            for (var i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].NextRunUtc < earliest)
                    earliest = _entries[i].NextRunUtc;

                if (ReferenceEquals(_entries[i].Task, task))
                    target = _entries[i];
            }

            if (target is null || dueUtc >= target.NextRunUtc)
                return;

            target.NextRunUtc = dueUtc;

            if (dueUtc < earliest)
                wakeState = _state;
        }

        wakeState?.SignalWake();
    }

    private void ThrowIfDisposed()
        => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Start()
    {
        ThrowIfDisposed();

        lock (_sync)
        {
            if (_loop is not null)
                throw new InvalidOperationException("Runtime scheduler is already started.");

            RunState state = new();
            state.EnterPass();

            _state = state;
            _loop = RunAsync(state);
        }
    }

    public async ValueTask StopAsync()
    {
        RunState? state;
        Task? loop;

        lock (_sync)
        {
            state = _state;
            loop = _loop;

            _state = null;
            _loop = null;
        }

        if (state is null || loop is null)
            return;

        await state.Stop.CancelAsync().ConfigureAwait(false);

        try
        {
            await loop.ConfigureAwait(false);

            // A pass already under way finishes: a half-written flush would leave its runtime's changes drained and unsent.
            foreach (Task running in RunningTasks())
                await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        finally
        {
            state.Dispose();
        }
    }

    private async Task RunAsync(RunState state)
    {
        try
        {
            CancellationToken cancellationToken = state.Stop.Token;

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    state.ConsumeWakeIfSignaled();

                    DateTime utcNow = DateTime.UtcNow;
                    TimeSpan delay = GetDelay(utcNow);

                    if (delay > TimeSpan.Zero)
                        await state.WaitAsync(delay, cancellationToken).ConfigureAwait(false);

                    ExecuteDue(DateTime.UtcNow, state);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    Log.RuntimeSchedulerLoopFailed(_logger, exception);
                }
            }
        }
        finally
        {
            state.Dispose();
        }
    }

    private TimeSpan GetDelay(DateTime utcNow)
    {
        lock (_sync)
        {
            if (_entries.Count == 0)
                return Timeout.InfiniteTimeSpan;

            DateTime next = _entries[0].NextRunUtc;

            for (var i = 1; i < _entries.Count; i++)
            {
                if (_entries[i].NextRunUtc < next)
                    next = _entries[i].NextRunUtc;
            }

            TimeSpan delay = next - utcNow;

            return delay <= TimeSpan.Zero
                ? TimeSpan.Zero
                : delay;
        }
    }

    /// <summary>Starts every task that is due, without waiting for it.</summary>
    /// <remarks>
    /// Tasks don't queue behind each other: the flush runs every 50 ms while sweeps run every minute over a whole store, so
    /// serial waiting would let a slow sweep delay every session's flush. A task still running at its next turn is skipped
    /// instead, so it never overlaps itself.
    /// </remarks>
    private void ExecuteDue(DateTime utcNow, RunState state)
    {
        List<Entry>? due = null;

        lock (_sync)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];

                if (entry.NextRunUtc > utcNow)
                    continue;

                entry.NextRunUtc = utcNow + entry.Task.Options.Interval;

                if (entry.Running is { IsCompleted: false })
                    continue;

                due ??= [];
                due.Add(entry);
            }
        }

        if (due is null)
            return;

        // Started outside the lock: a task's first stretch runs synchronously and takes locks of its own.
        for (var i = 0; i < due.Count; i++)
        {
            state.EnterPass();
            Task running = RunTaskAsync(due[i].Task, utcNow, state);

            lock (_sync)
                due[i].Running = running;
        }
    }

    private async Task RunTaskAsync(RuntimeScheduledTask task, DateTime utcNow, RunState state)
    {
        CancellationToken cancellationToken = default;

        try
        {
            cancellationToken = state.Stop.Token;
            await task.ExecuteAsync(utcNow, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Log.RuntimeScheduledTaskFailed(_logger, exception, task.GetType().Name);
        }
        finally
        {
            state.Dispose();
        }
    }

    /// <summary>The passes still in flight, so a stop waits for them rather than tearing them off mid-write.</summary>
    private Task[] RunningTasks()
    {
        lock (_sync)
        {
            List<Task> running = [];

            for (var i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Running is Task task && !task.IsCompleted)
                    running.Add(task);
            }

            return [.. running];
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        await StopAsync().ConfigureAwait(false);

        _disposed = true;

        lock (_sync)
            _entries.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        RunState? state;

        lock (_sync)
        {
            state = _state;
            _state = null;
            _loop = null;
            _entries.Clear();
        }

        if (state is null)
            return;

        state.Stop.Cancel();
        state.Dispose();
    }
}
