using System;

namespace NE.Standard.UI.Shell.Commands;

/// <summary>
/// Thrown when a command invocation exceeds its configured rate limit; refused like any <see cref="UnauthorizedAccessException"/>,
/// and told to the reader as rate-limited rather than as forbidden.
/// </summary>
public sealed class UICommandRateLimitedException : UnauthorizedAccessException
{
    /// <summary>Initializes the exception.</summary>
    public UICommandRateLimitedException() { }

    /// <summary>Initializes the exception with a message.</summary>
    public UICommandRateLimitedException(string message) : base(message) { }

    /// <summary>Initializes the exception with a message and an inner exception.</summary>
    public UICommandRateLimitedException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>Initializes the exception with a message and how long remains until another call is allowed.</summary>
    public UICommandRateLimitedException(string message, TimeSpan retryAfter) : base(message)
    {
        RetryAfter = retryAfter > TimeSpan.Zero ? retryAfter : TimeSpan.Zero;
    }

    /// <summary>Gets how long remains until another invocation may proceed.</summary>
    public TimeSpan RetryAfter { get; }
}
