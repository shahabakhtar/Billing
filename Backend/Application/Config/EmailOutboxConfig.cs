namespace Billing.Application.Config;

/// <summary>How the background worker delivers queued emails. Bound from the "EmailOutbox" section.</summary>
public class EmailOutboxConfig
{
    /// <summary>Turns the background worker off (the tests drive delivery themselves).</summary>
    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;

    /// <summary>Total tries per email, including the first. After the last one the email is marked Failed.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Wait before the first retry. Each later retry waits twice as long as the one before.</summary>
    public int RetryBaseDelaySeconds { get; set; } = 60;
}
