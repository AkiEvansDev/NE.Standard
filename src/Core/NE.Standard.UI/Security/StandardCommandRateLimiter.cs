using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Shell.Commands;

namespace NE.Standard.UI.Security;

/// <summary>
/// Bounded in-memory sliding-window implementation of <see cref="IUICommandRateLimiter"/>.
/// </summary>
internal sealed class StandardCommandRateLimiter : IUICommandRateLimiter
{
    private const int ExactTimestampLimit = 128;

    private readonly record struct BucketKey(string Policy, string PartitionKey);

    private sealed class RateBucket
    {
        public Queue<long>? Timestamps;
        public long WindowStartTicks;
        public int PreviousCount;
        public int CurrentCount;
        public int MaxRequests;
        public long WindowTicks;
        public long LastSeenTicks;
        public bool UsesApproximation;
    }

    private readonly int _maxEntries;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _sync = new();
    private readonly OrderedDictionary<BucketKey, RateBucket> _buckets = [];

    public StandardCommandRateLimiter(UIApplication application, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(application);

        _maxEntries = application.Security.MaxRateLimitEntries;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ValueTask<UICommandRateLimitDecision> AcquireAsync(string policy, string partitionKey, int maxRequests, TimeSpan window, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(policy);
        ArgumentException.ThrowIfNullOrWhiteSpace(partitionKey);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRequests);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);

        var windowTicks = DurationToTicks(window);
        BucketKey key = new(policy, partitionKey);

        lock (_sync)
        {
            var now = _timeProvider.GetTimestamp();

            if (!_buckets.TryGetValue(key, out RateBucket? bucket))
            {
                EnsureCapacityNoLock(now);
                bucket = CreateBucket(maxRequests, windowTicks, now);
                _buckets.Add(key, bucket);
            }
            else if (bucket.UsesApproximation != (maxRequests > ExactTimestampLimit) || bucket.WindowTicks != windowTicks)
            {
                bucket = CreateBucket(maxRequests, windowTicks, now);
                _ = _buckets.Remove(key);
                _buckets.Add(key, bucket);
            }
            else
            {
                bucket.MaxRequests = maxRequests;
                _ = _buckets.Remove(key);
                _buckets.Add(key, bucket);
            }

            UICommandRateLimitDecision decision = bucket.UsesApproximation
                ? TryAcquireApproximate(bucket, maxRequests, windowTicks, now)
                : TryAcquireExact(bucket, maxRequests, windowTicks, now);

            return new ValueTask<UICommandRateLimitDecision>(decision);
        }
    }

    private static RateBucket CreateBucket(int maxRequests, long windowTicks, long now)
        => maxRequests > ExactTimestampLimit
            ? new RateBucket
            {
                WindowStartTicks = now,
                MaxRequests = maxRequests,
                WindowTicks = windowTicks,
                LastSeenTicks = now,
                UsesApproximation = true
            }
            : new RateBucket
            {
                Timestamps = new Queue<long>(Math.Min(maxRequests, 16)),
                MaxRequests = maxRequests,
                WindowTicks = windowTicks,
                LastSeenTicks = now
            };

    private UICommandRateLimitDecision TryAcquireExact(RateBucket bucket, int maxRequests, long windowTicks, long now)
    {
        Queue<long> timestamps = bucket.Timestamps!;

        while (timestamps.Count > 0 && now - timestamps.Peek() >= windowTicks)
            _ = timestamps.Dequeue();

        if (timestamps.Count >= maxRequests)
        {
            var remainingTicks = windowTicks - (now - timestamps.Peek());
            return UICommandRateLimitDecision.Refused(TicksToDuration(remainingTicks));
        }

        timestamps.Enqueue(now);
        bucket.LastSeenTicks = now;

        return UICommandRateLimitDecision.Allow;
    }

    private UICommandRateLimitDecision TryAcquireApproximate(RateBucket bucket, int maxRequests, long windowTicks, long now)
    {
        var elapsed = now - bucket.WindowStartTicks;

        if (elapsed >= windowTicks * 2)
        {
            bucket.PreviousCount = 0;
            bucket.CurrentCount = 0;
            bucket.WindowStartTicks = now;
            elapsed = 0;
        }
        else if (elapsed >= windowTicks)
        {
            bucket.PreviousCount = bucket.CurrentCount;
            bucket.CurrentCount = 0;
            bucket.WindowStartTicks += windowTicks;
            elapsed = now - bucket.WindowStartTicks;
        }

        var previousWeight = 1.0 - ((double)elapsed / windowTicks);
        var estimated = bucket.CurrentCount + (bucket.PreviousCount * previousWeight);

        if (estimated + 1.0 > maxRequests + 1e-9)
        {
            var excess = estimated + 1.0 - maxRequests;
            var retryTicks = bucket.PreviousCount > 0
                ? (long)Math.Ceiling(excess / bucket.PreviousCount * windowTicks)
                : windowTicks - elapsed;

            return UICommandRateLimitDecision.Refused(TicksToDuration(Math.Clamp(retryTicks, 1L, windowTicks)));
        }

        bucket.CurrentCount++;
        bucket.LastSeenTicks = now;

        return UICommandRateLimitDecision.Allow;
    }

    private void EnsureCapacityNoLock(long now)
    {
        if (_buckets.Count < _maxEntries)
            return;

        for (var i = _buckets.Count - 1; i >= 0; i--)
        {
            RateBucket candidate = _buckets.GetAt(i).Value;
            var lifetime = candidate.UsesApproximation ? candidate.WindowTicks * 2 : candidate.WindowTicks;

            if (now - candidate.LastSeenTicks >= lifetime)
                _buckets.RemoveAt(i);
        }

        for (var i = 0; i < _buckets.Count && _buckets.Count >= _maxEntries; i++)
        {
            if (!IsSaturatedNoLock(_buckets.GetAt(i).Value, now))
            {
                _buckets.RemoveAt(i);
                i--;
            }
        }

        while (_buckets.Count >= _maxEntries)
            _buckets.RemoveAt(0);
    }

    private static bool IsSaturatedNoLock(RateBucket bucket, long now)
    {
        if (!bucket.UsesApproximation)
        {
            Queue<long> timestamps = bucket.Timestamps!;

            while (timestamps.Count > 0 && now - timestamps.Peek() >= bucket.WindowTicks)
                _ = timestamps.Dequeue();

            return timestamps.Count >= bucket.MaxRequests;
        }

        var elapsed = now - bucket.WindowStartTicks;

        if (elapsed >= bucket.WindowTicks * 2)
            return false;

        double estimated;

        if (elapsed >= bucket.WindowTicks)
        {
            var nextElapsed = elapsed - bucket.WindowTicks;
            estimated = bucket.CurrentCount * (1.0 - ((double)nextElapsed / bucket.WindowTicks));
        }
        else
        {
            estimated = bucket.CurrentCount + (bucket.PreviousCount * (1.0 - ((double)elapsed / bucket.WindowTicks)));
        }

        return estimated + 1.0 > bucket.MaxRequests + 1e-9;
    }

    private long DurationToTicks(TimeSpan duration)
        => Math.Max(1L, (long)Math.Ceiling(duration.TotalSeconds * _timeProvider.TimestampFrequency));

    private TimeSpan TicksToDuration(long ticks)
        => ticks <= 0
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds((double)ticks / _timeProvider.TimestampFrequency);
}
