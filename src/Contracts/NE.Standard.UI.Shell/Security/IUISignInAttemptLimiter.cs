using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Runtime;

namespace NE.Standard.UI.Shell.Security;

/// <summary>
/// Verdict of a sign-in attempt check or failure record.
/// </summary>
public readonly record struct UISignInAttemptDecision(bool Allowed, TimeSpan RetryAfter)
{
    /// <summary>An allowed sign-in attempt.</summary>
    public static UISignInAttemptDecision Allow => new(Allowed: true, TimeSpan.Zero);

    /// <summary>A locked-out sign-in attempt with how long remains until the lockout lifts.</summary>
    public static UISignInAttemptDecision LockedOut(TimeSpan retryAfter)
        => new(Allowed: false, retryAfter > TimeSpan.Zero ? retryAfter : TimeSpan.Zero);
}

/// <summary>
/// Tracks failed sign-in attempts across subject, remote address, and their pair so credential stuffing and password spraying
/// are bounded without penalizing valid sign-ins.
/// </summary>
public interface IUISignInAttemptLimiter
{
    /// <summary>Checks whether a sign-in attempt for <paramref name="subject"/> from <paramref name="remoteAddress"/> may proceed now.</summary>
    ValueTask<UISignInAttemptDecision> CheckAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default);

    /// <summary>Records a failed sign-in attempt and returns the updated decision.</summary>
    ValueTask<UISignInAttemptDecision> RecordFailureAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default);

    /// <summary>Clears recorded pair failures for <paramref name="subject"/> from <paramref name="remoteAddress"/> after a valid sign-in.</summary>
    ValueTask RecordSuccessAsync(string? subject, IPAddress? remoteAddress, CancellationToken cancellationToken = default);
}

/// <summary>
/// Connection-aware conveniences over <see cref="IUISignInAttemptLimiter"/>.
/// </summary>
public static class UISignInAttemptLimiterExtensions
{
    /// <summary>Checks whether a sign-in attempt for <paramref name="subject"/> over <paramref name="connection"/> may proceed now.</summary>
    public static ValueTask<UISignInAttemptDecision> CheckAsync(this IUISignInAttemptLimiter limiter, string? subject, UIConnectionInfo? connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limiter);

        return limiter.CheckAsync(subject, connection?.RemoteAddress, cancellationToken);
    }

    /// <summary>Records a failed sign-in attempt for <paramref name="subject"/> over <paramref name="connection"/>.</summary>
    public static ValueTask<UISignInAttemptDecision> RecordFailureAsync(this IUISignInAttemptLimiter limiter, string? subject, UIConnectionInfo? connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limiter);

        return limiter.RecordFailureAsync(subject, connection?.RemoteAddress, cancellationToken);
    }

    /// <summary>Clears recorded pair failures for <paramref name="subject"/> over <paramref name="connection"/> after a valid sign-in.</summary>
    public static ValueTask RecordSuccessAsync(this IUISignInAttemptLimiter limiter, string? subject, UIConnectionInfo? connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limiter);

        return limiter.RecordSuccessAsync(subject, connection?.RemoteAddress, cancellationToken);
    }
}
