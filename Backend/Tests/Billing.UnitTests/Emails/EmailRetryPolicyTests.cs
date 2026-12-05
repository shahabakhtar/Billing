using Billing.Application.Emails;

namespace Billing.UnitTests.Emails;

public class EmailRetryPolicyTests
{
    private static readonly DateTime FailedAt = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, 60)]    // 1 minute after the first failure
    [InlineData(2, 120)]   // 2 minutes after the second
    [InlineData(3, 240)]   // then 4 minutes
    public void NextAttemptAt_DoublesTheDelayAfterEachFailure(int attempts, int expectedSeconds)
    {
        var next = EmailRetryPolicy.NextAttemptAt(attempts, FailedAt, baseDelaySeconds: 60);

        Assert.Equal(FailedAt.AddSeconds(expectedSeconds), next);
    }

    [Fact]
    public void NextAttemptAt_WithAZeroBaseDelay_RetriesImmediately()
    {
        Assert.Equal(FailedAt, EmailRetryPolicy.NextAttemptAt(2, FailedAt, baseDelaySeconds: 0));
    }

    [Fact]
    public void NextAttemptAt_CapsTheDelaySoAHugeAttemptCountCannotOverflow()
    {
        var next = EmailRetryPolicy.NextAttemptAt(500, FailedAt, baseDelaySeconds: 60);

        Assert.Equal(FailedAt.AddSeconds(60 * 1024), next);
    }

    [Theory]
    [InlineData(1, 3, false)]
    [InlineData(2, 3, false)]
    [InlineData(3, 3, true)]
    [InlineData(4, 3, true)]
    [InlineData(1, 0, true)]   // a misconfigured 0 still allows exactly one try
    public void ShouldGiveUp_AfterMaxAttempts(int attempts, int maxAttempts, bool expected)
    {
        Assert.Equal(expected, EmailRetryPolicy.ShouldGiveUp(attempts, maxAttempts));
    }
}
