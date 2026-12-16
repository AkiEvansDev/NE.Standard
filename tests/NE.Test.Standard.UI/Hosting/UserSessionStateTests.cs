using System;
using NE.Standard.UI.Shell.Sessions;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Idleness is the time since the session was last seen, measured against a timeout of any length.</summary>
public sealed class UserSessionStateTests
{
    [Fact]
    public void ASessionIdlesOutOnceItsTimeoutHasPassed()
    {
        DateTime seen = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        UserSessionState session = new() { SessionId = "s", Language = "en", LastSeenAtUtc = seen };
        UISessionOptions options = new() { IdleTimeout = TimeSpan.FromHours(2) };

        Assert.False(session.IsIdle(options, seen.AddHours(1)));
        Assert.True(session.IsIdle(options, seen.AddHours(2)));
    }

    [Fact]
    public void ATimeoutAsLongAsTimeSpanAllowsNeverIdlesOut()
    {
        UserSessionState session = new() { SessionId = "s", Language = "en", LastSeenAtUtc = DateTime.UtcNow };
        UISessionOptions options = new() { IdleTimeout = TimeSpan.MaxValue, UnclaimedIdleTimeout = TimeSpan.MaxValue };

        Assert.False(session.IsIdle(options, DateTime.UtcNow));
        Assert.False((session with { IsUnclaimed = true }).IsIdle(options, DateTime.MaxValue));
    }
}
