namespace Billing.Application.Config;

/// <summary>How often the background job moves unpaid invoices on. Bound from the "SubscriptionLifecycle" section.</summary>
public class SubscriptionLifecycleConfig
{
    /// <summary>Turns the background job off (the tests run it themselves).</summary>
    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 3600;
}
