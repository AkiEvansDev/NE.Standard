using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using NE.Standard.UI.Scheduling;
using Xunit;

namespace NE.Test.Standard.UI.Scheduling;

/// <summary>Disposing <see cref="RuntimeScheduler"/> cancels in-flight scheduled work before releasing the underlying token source.</summary>
public sealed class RuntimeSchedulerDisposeTests
{
    [Fact]
    public async Task DisposingSchedulerWhileTaskIsInFlightCancelsTokenWithoutDisposingItEarly()
    {
        for (var iteration = 0; iteration < 32; iteration++)
        {
            TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource<bool> tokenRemainedUsable = new(TaskCreationOptions.RunContinuationsAsynchronously);

            RuntimeScheduler scheduler = new(NullLogger.Instance);
            scheduler.Add(new ProbeScheduledTask(entered, release, tokenRemainedUsable));
            scheduler.Start();

            await entered.Task.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);

            DisposeSynchronously(scheduler);
            release.SetResult();

            Assert.True(await tokenRemainedUsable.Task.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken));
        }
    }

    private static void DisposeSynchronously(RuntimeScheduler scheduler)
        => scheduler.Dispose();

    private sealed class ProbeScheduledTask(TaskCompletionSource entered, TaskCompletionSource release, TaskCompletionSource<bool> tokenRemainedUsable)
        : RuntimeScheduledTask(new RuntimeScheduledTaskOptions { Interval = TimeSpan.FromMilliseconds(2) })
    {
        public override async ValueTask ExecuteAsync(DateTime utcNow, CancellationToken cancellationToken)
        {
            _ = entered.TrySetResult();
            await release.Task.ConfigureAwait(false);

            try
            {
                _ = cancellationToken.WaitHandle;
                _ = tokenRemainedUsable.TrySetResult(cancellationToken.IsCancellationRequested);
            }
            catch (ObjectDisposedException)
            {
                _ = tokenRemainedUsable.TrySetResult(false);
            }
        }
    }
}
