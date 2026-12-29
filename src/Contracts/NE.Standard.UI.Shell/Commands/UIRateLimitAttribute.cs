using System;
using System.Net;
using System.Threading.Tasks;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Shell.Commands;

/// <summary>
/// Caps how many times a command (or every command on a controller) may run within a rolling time window, partitioned by caller.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class UIRateLimitAttribute : Attribute, IUICommandFilter
{
    /// <summary>
    /// Restricts invocations to at most <paramref name="maxRequests"/> within <paramref name="windowSeconds"/> seconds.
    /// </summary>
    public UIRateLimitAttribute(int maxRequests, int windowSeconds = 60)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRequests);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSeconds);

        MaxRequests = maxRequests;
        WindowSeconds = windowSeconds;
    }

    /// <summary>Gets the maximum number of permitted invocations within <see cref="Window"/>.</summary>
    public int MaxRequests { get; }

    /// <summary>Gets the rolling window length in seconds.</summary>
    public int WindowSeconds { get; }

    /// <summary>Gets the rolling window as a <see cref="TimeSpan"/>.</summary>
    public TimeSpan Window => TimeSpan.FromSeconds(WindowSeconds);

    /// <summary>Gets how callers are partitioned into separate rate-limit buckets.</summary>
    public UIRateLimitPartition Partition { get; init; } = UIRateLimitPartition.Client;

    /// <summary>Gets an optional shared policy key; when unset, each <c>route:command</c> pair gets its own bucket.</summary>
    public string? PolicyName { get; init; }

    /// <inheritdoc />
    public int Order { get; init; } = -1000;

    /// <inheritdoc />
    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.Services.GetService(typeof(IUICommandRateLimiter)) is not IUICommandRateLimiter limiter)
            throw new InvalidOperationException($"No '{nameof(IUICommandRateLimiter)}' is registered in the application service provider.");

        var policy = string.IsNullOrWhiteSpace(PolicyName)
            ? $"{context.Route.Route}:{context.Command.Name}"
            : PolicyName.Trim();
        var partitionKey = ResolvePartitionKey(context, Partition);

        UICommandRateLimitDecision decision = await limiter
            .AcquireAsync(policy, partitionKey, MaxRequests, Window, context.CancellationToken)
            .ConfigureAwait(false);

        if (!decision.Allowed)
            throw new UICommandRateLimitedException($"Command '{context.Command.Name}' exceeded its rate limit of {MaxRequests} in {Window}.", decision.RetryAfter);

        await next().ConfigureAwait(false);
    }

    private static string ResolvePartitionKey(UICommandFilterContext context, UIRateLimitPartition partition)
    {
        IUserSessionContext session = context.Handle.Session;
        IPAddress? remoteAddress = context.Connection.RemoteAddress;
        var formattedAddress = remoteAddress is null
            ? null
            : (remoteAddress.IsIPv4MappedToIPv6 ? remoteAddress.MapToIPv4() : remoteAddress).ToString();

        return partition switch
        {
            UIRateLimitPartition.Global => "*",
            UIRateLimitPartition.Session => $"s:{session.SessionId}",
            UIRateLimitPartition.RemoteAddress => formattedAddress is not null
                ? $"ip:{formattedAddress}"
                : $"s:{session.SessionId}",
            UIRateLimitPartition.Client or UIRateLimitPartition.User => session.IsAuthenticated && !string.IsNullOrWhiteSpace(session.UserId)
                ? $"u:{session.UserId.Trim()}"
                : formattedAddress is not null
                    ? $"ip:{formattedAddress}"
                    : $"s:{session.SessionId}",
            _ => $"s:{session.SessionId}"
        };
    }
}
