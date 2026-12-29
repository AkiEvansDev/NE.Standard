using System;
using System.Threading;
using System.Threading.Tasks;

namespace NE.Standard.UI.Shell.Commands;

/// <summary>
/// Identifies how a <see cref="UIRateLimitAttribute"/> partitions its command allowance across callers.
/// </summary>
public enum UIRateLimitPartition
{
    /// <summary>Partitions by signed-in user id when authenticated, otherwise by connection remote address or session id.</summary>
    Client = 0,

    /// <summary>Partitions by <c>Connection.RemoteAddress</c>, falling back to session id when no remote address is reported.</summary>
    RemoteAddress = 1,

    /// <summary>Partitions by <c>Handle.Session.SessionId</c>.</summary>
    Session = 2,

    /// <summary>Partitions by <c>Handle.Session.UserId</c> when authenticated, falling back to remote address or session id.</summary>
    User = 3,

    /// <summary>Shares one bucket across every caller of the command or policy.</summary>
    Global = 4
}

/// <summary>
/// Verdict of a command rate-limit acquisition attempt.
/// </summary>
public readonly record struct UICommandRateLimitDecision(bool Allowed, TimeSpan RetryAfter)
{
    /// <summary>An allowed command invocation.</summary>
    public static UICommandRateLimitDecision Allow => new(Allowed: true, TimeSpan.Zero);

    /// <summary>A refused command invocation with how long remains until capacity frees up.</summary>
    public static UICommandRateLimitDecision Refused(TimeSpan retryAfter)
        => new(Allowed: false, retryAfter > TimeSpan.Zero ? retryAfter : TimeSpan.Zero);
}

/// <summary>
/// Enforces sliding-window command invocation limits declared via <see cref="UIRateLimitAttribute"/>.
/// </summary>
public interface IUICommandRateLimiter
{
    /// <summary>
    /// Attempts to consume one invocation permit in <paramref name="policy"/> for <paramref name="partitionKey"/> under a limit of
    /// <paramref name="maxRequests"/> per <paramref name="window"/>.
    /// </summary>
    ValueTask<UICommandRateLimitDecision> AcquireAsync(string policy, string partitionKey, int maxRequests, TimeSpan window, CancellationToken cancellationToken = default);
}
