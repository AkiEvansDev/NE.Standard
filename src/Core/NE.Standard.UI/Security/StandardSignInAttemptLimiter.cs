using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Shell.Security;

namespace NE.Standard.UI.Security;

/// <summary>
/// Bounded in-memory implementation of <see cref="IUISignInAttemptLimiter"/> tracking pair, remote-address, and subject failure streaks.
/// </summary>
internal sealed class StandardSignInAttemptLimiter : IUISignInAttemptLimiter
{
    private enum BucketKind : byte
    {
        Pair = 0,
        Address = 1,
        Subject = 2
    }

    private readonly record struct BucketKey(BucketKind Kind, string First, string Second);

    private sealed class FailureBucket
    {
        public int Failures;
        public long WindowStartedTicks;
        public long LockedUntilTicks;
    }

    private readonly UISignInAttemptOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _sync = new();
    private readonly OrderedDictionary<BucketKey, FailureBucket> _buckets = [];

    public StandardSignInAttemptLimiter(UIApplication application, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(application);

        _options = application.Security.SignInAttempts;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ValueTask<UISignInAttemptDecision> CheckAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedSubject = NormalizeSubject(subject);
        var normalizedAddress = NormalizeAddress(remoteAddress);

        lock (_sync)
        {
            var now = _timeProvider.GetTimestamp();
            var windowTicks = DurationToTicks(_options.FailureWindow);
            var remainingTicks = GetActiveLockoutNoLock(normalizedSubject, normalizedAddress, now, windowTicks);

            return remainingTicks > 0
                ? new ValueTask<UISignInAttemptDecision>(UISignInAttemptDecision.LockedOut(TicksToDuration(remainingTicks)))
                : new ValueTask<UISignInAttemptDecision>(UISignInAttemptDecision.Allow);
        }
    }

    public ValueTask<UISignInAttemptDecision> RecordFailureAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedSubject = NormalizeSubject(subject);
        var normalizedAddress = NormalizeAddress(remoteAddress);

        lock (_sync)
        {
            var now = _timeProvider.GetTimestamp();
            var windowTicks = DurationToTicks(_options.FailureWindow);
            var existingLockout = GetActiveLockoutNoLock(normalizedSubject, normalizedAddress, now, windowTicks);

            if (existingLockout > 0)
                return new ValueTask<UISignInAttemptDecision>(UISignInAttemptDecision.LockedOut(TicksToDuration(existingLockout)));

            var lockoutTicks = DurationToTicks(_options.LockoutDuration);
            var trippedTicks = 0L;

            if (_options.MaxFailedAttempts > 0 && (normalizedSubject is not null || normalizedAddress is not null))
            {
                BucketKey pairKey = new(BucketKind.Pair, normalizedSubject ?? string.Empty, normalizedAddress ?? string.Empty);
                trippedTicks = Math.Max(trippedTicks, IncrementBucketNoLock(pairKey, _options.MaxFailedAttempts, now, windowTicks, lockoutTicks));
            }

            if (_options.MaxFailedAttemptsPerAddress > 0 && normalizedAddress is not null)
            {
                BucketKey addressKey = new(BucketKind.Address, normalizedAddress, string.Empty);
                trippedTicks = Math.Max(trippedTicks, IncrementBucketNoLock(addressKey, _options.MaxFailedAttemptsPerAddress, now, windowTicks, lockoutTicks));
            }

            if (_options.MaxFailedAttemptsPerSubject > 0 && normalizedSubject is not null)
            {
                BucketKey subjectKey = new(BucketKind.Subject, normalizedSubject, string.Empty);
                trippedTicks = Math.Max(trippedTicks, IncrementBucketNoLock(subjectKey, _options.MaxFailedAttemptsPerSubject, now, windowTicks, lockoutTicks));
            }

            return trippedTicks > 0
                ? new ValueTask<UISignInAttemptDecision>(UISignInAttemptDecision.LockedOut(TicksToDuration(trippedTicks)))
                : new ValueTask<UISignInAttemptDecision>(UISignInAttemptDecision.Allow);
        }
    }

    public ValueTask RecordSuccessAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_options.MaxFailedAttempts <= 0)
            return ValueTask.CompletedTask;

        var normalizedSubject = NormalizeSubject(subject);
        var normalizedAddress = NormalizeAddress(remoteAddress);

        if (normalizedSubject is null && normalizedAddress is null)
            return ValueTask.CompletedTask;

        lock (_sync)
            _ = _buckets.Remove(new BucketKey(BucketKind.Pair, normalizedSubject ?? string.Empty, normalizedAddress ?? string.Empty));

        return ValueTask.CompletedTask;
    }

    private static string? NormalizeSubject(string? subject)
        => string.IsNullOrWhiteSpace(subject) ? null : subject.Trim().ToUpperInvariant();

    private static string? NormalizeAddress(IPAddress? remoteAddress)
        => remoteAddress is null
            ? null
            : (remoteAddress.IsIPv4MappedToIPv6 ? remoteAddress.MapToIPv4() : remoteAddress).ToString();

    private long GetActiveLockoutNoLock(string? normalizedSubject, string? normalizedAddress, long now, long windowTicks)
    {
        var remaining = 0L;

        if (_options.MaxFailedAttempts > 0 && (normalizedSubject is not null || normalizedAddress is not null))
            remaining = Math.Max(remaining, ReadRemainingLockoutNoLock(new BucketKey(BucketKind.Pair, normalizedSubject ?? string.Empty, normalizedAddress ?? string.Empty), now, windowTicks));

        if (_options.MaxFailedAttemptsPerAddress > 0 && normalizedAddress is not null)
            remaining = Math.Max(remaining, ReadRemainingLockoutNoLock(new BucketKey(BucketKind.Address, normalizedAddress, string.Empty), now, windowTicks));

        if (_options.MaxFailedAttemptsPerSubject > 0 && normalizedSubject is not null)
            remaining = Math.Max(remaining, ReadRemainingLockoutNoLock(new BucketKey(BucketKind.Subject, normalizedSubject, string.Empty), now, windowTicks));

        return remaining;
    }

    private long ReadRemainingLockoutNoLock(BucketKey key, long now, long windowTicks)
    {
        if (!_buckets.TryGetValue(key, out FailureBucket? bucket))
            return 0;

        if (bucket.LockedUntilTicks > now)
        {
            PromoteNoLock(key, bucket);
            return bucket.LockedUntilTicks - now;
        }

        if (IsExpired(bucket, now, windowTicks))
            _ = _buckets.Remove(key);

        return 0;
    }

    private long IncrementBucketNoLock(BucketKey key, int threshold, long now, long windowTicks, long lockoutTicks)
    {
        if (_buckets.TryGetValue(key, out FailureBucket? bucket))
        {
            if (IsExpired(bucket, now, windowTicks))
            {
                bucket.Failures = 0;
                bucket.WindowStartedTicks = now;
                bucket.LockedUntilTicks = 0;
            }

            PromoteNoLock(key, bucket);
        }
        else
        {
            EnsureCapacityNoLock(now, windowTicks);
            bucket = new FailureBucket { WindowStartedTicks = now };
            _buckets.Add(key, bucket);
        }

        bucket.Failures++;

        if (bucket.Failures < threshold)
            return 0;

        bucket.LockedUntilTicks = now + lockoutTicks;

        return lockoutTicks;
    }

    private void PromoteNoLock(BucketKey key, FailureBucket bucket)
    {
        _ = _buckets.Remove(key);
        _buckets.Add(key, bucket);
    }

    private void EnsureCapacityNoLock(long now, long windowTicks)
    {
        var maxEntries = _options.MaxTrackedEntries;

        if (_buckets.Count < maxEntries)
            return;

        for (var i = _buckets.Count - 1; i >= 0; i--)
        {
            if (IsExpired(_buckets.GetAt(i).Value, now, windowTicks))
                _buckets.RemoveAt(i);
        }

        for (var i = 0; i < _buckets.Count && _buckets.Count >= maxEntries; i++)
        {
            if (_buckets.GetAt(i).Value.LockedUntilTicks <= now)
            {
                _buckets.RemoveAt(i);
                i--;
            }
        }

        while (_buckets.Count >= maxEntries)
            _buckets.RemoveAt(0);
    }

    private static bool IsExpired(FailureBucket bucket, long now, long windowTicks)
        => bucket.LockedUntilTicks > 0
            ? bucket.LockedUntilTicks <= now
            : now - bucket.WindowStartedTicks >= windowTicks;

    private long DurationToTicks(TimeSpan duration)
        => Math.Max(1L, (long)Math.Ceiling(duration.TotalSeconds * _timeProvider.TimestampFrequency));

    private TimeSpan TicksToDuration(long ticks)
        => ticks <= 0
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds((double)ticks / _timeProvider.TimestampFrequency);
}
