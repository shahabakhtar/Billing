namespace Billing.Application.Config;

/// <summary>How often the background job publishes scheduled plans. Bound from the "PlanPublishSchedule" section.</summary>
public class PlanPublishScheduleConfig
{
    /// <summary>Turns the background job off (the tests run it themselves).</summary>
    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 60;
}
