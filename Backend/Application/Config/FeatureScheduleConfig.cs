namespace Billing.Application.Config;

/// <summary>How often the background job enables features whose end time has passed. Bound from the "FeatureSchedule" section.</summary>
public class FeatureScheduleConfig
{
    /// <summary>Turns the background job off (the tests run it themselves).</summary>
    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 60;
}
