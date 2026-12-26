using NE.Standard.UI.Server.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>One session's parallel requests share one allowance, and nothing a request counted is lost or kept past it.</summary>
public sealed class WebSessionAllowanceTests
{
    private const string SessionId = "allowance-session";
    private const long Limit = 20;

    [Fact]
    public void ParallelClaimsShareOneAllowance()
    {
        WebSessionAllowance allowance = new();
        using WebSessionAllowance.Claim first = allowance.Open(SessionId, Limit);
        using WebSessionAllowance.Claim second = allowance.Open(SessionId, Limit);

        Assert.True(first.TryReserve(15));
        Assert.False(second.TryReserve(8));
        Assert.True(second.TryReserve(5));
        Assert.Equal(0, first.Remaining);
    }

    /// <summary>
    /// A claim told what the store held before another request's file landed there still counts that file once it is committed.
    /// </summary>
    [Fact]
    public void BytesCommittedWhileAClaimIsOpenStillCountForIt()
    {
        WebSessionAllowance allowance = new();
        using WebSessionAllowance.Claim reading = allowance.Open(SessionId, Limit);
        using WebSessionAllowance.Claim saving = allowance.Open(SessionId, Limit);

        reading.HoldElsewhere(0);
        Assert.True(saving.TryReserve(10));
        saving.Commit();

        Assert.Equal(10, reading.Remaining);
    }

    /// <summary>Two sessions each within their own limit still share the process-wide one, and the refusal says which limit it was.</summary>
    [Fact]
    public void SessionsShareTheProcessWideLimit()
    {
        WebSessionAllowance allowance = new();
        using WebSessionAllowance.Claim first = allowance.Open(SessionId, Limit, totalLimit: 30);
        using WebSessionAllowance.Claim second = allowance.Open("another-session", Limit, totalLimit: 30);

        Assert.True(first.TryReserve(20));
        Assert.True(second.TotalIsTighter);
        Assert.True(second.TryReserve(10));
        Assert.False(second.TryReserve(1));
        Assert.True(second.TotalRefused);
        Assert.True(allowance.ReportTotalReached());
        Assert.False(allowance.ReportTotalReached());
    }

    [Fact]
    public void DisposedClaimLetsGoOfWhatItNeitherCommittedNorKept()
    {
        WebSessionAllowance allowance = new();

        using (WebSessionAllowance.Claim failed = allowance.Open(SessionId, Limit))
            Assert.True(failed.TryReserve(12));

        using WebSessionAllowance.Claim next = allowance.Open(SessionId, Limit);

        Assert.Equal(Limit, next.Remaining);
    }

    [Fact]
    public void KeptBytesCountUntilReleased()
    {
        WebSessionAllowance allowance = new();
        long kept;

        using (WebSessionAllowance.Claim staging = allowance.Open(SessionId, Limit))
        {
            Assert.True(staging.TryReserve(12));
            kept = staging.Keep();
        }

        using (WebSessionAllowance.Claim meanwhile = allowance.Open(SessionId, Limit))
            Assert.Equal(Limit - 12, meanwhile.Remaining);

        allowance.Release(SessionId, kept);

        using WebSessionAllowance.Claim after = allowance.Open(SessionId, Limit);

        Assert.Equal(Limit, after.Remaining);
    }

    [Fact]
    public void CommitWithoutProcessRetentionLeavesNoUnboundedCommitQueueEntries()
    {
        WebSessionAllowance allowance = new();

        for (var i = 0; i < 16; i++)
        {
            using WebSessionAllowance.Claim claim = allowance.Open(SessionId, Limit);
            Assert.True(claim.TryReserve(10));
            claim.Commit();
        }

        Assert.Equal(0, allowance.CommittedSince(System.DateTime.MinValue));
    }
}
