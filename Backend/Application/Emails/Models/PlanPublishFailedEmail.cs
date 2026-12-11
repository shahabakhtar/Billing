namespace Billing.Application.Emails;

/// <summary>Sent to the admin who scheduled a plan when its scheduled publish failed the check. Template: PlanPublishFailed.razor.</summary>
public sealed record PlanPublishFailedEmail(string FirstName, string PlanName, DateTime ScheduledAt, IReadOnlyList<string> Problems) : IEmailModel;
