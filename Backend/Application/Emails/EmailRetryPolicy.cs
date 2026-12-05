namespace Billing.Application.Emails;

/// <summary>When to retry a failed email, and when to give up.</summary>
public static class EmailRetryPolicy
{
    /// <summary>True when an email that has failed <paramref name="attempts"/> times should not be tried again.</summary>
    public static bool ShouldGiveUp(int attempts, int maxAttempts) => attempts >= Math.Max(1, maxAttempts);

    /// <summary>
    /// The time of the next try after <paramref name="attempts"/> failures: base delay, then 2×, 4×, …
    /// With a 60 second base: 1 minute after the first failure, 2 minutes after the second.
    /// </summary>
    public static DateTime NextAttemptAt(int attempts, DateTime failedAtUtc, int baseDelaySeconds)
    {
        var exponent = Math.Clamp(attempts - 1, 0, 10);
        var delaySeconds = Math.Max(0, baseDelaySeconds) * (1L << exponent);
        return failedAtUtc.AddSeconds(delaySeconds);
    }
}
