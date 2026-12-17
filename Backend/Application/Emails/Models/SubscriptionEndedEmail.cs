namespace Billing.Application.Emails;

/// <summary>
/// Sent when a renewal is refused because the plan is no longer on sale.
/// Template: Infrastructure/Emails/Templates/SubscriptionEnded.razor.
/// </summary>
public sealed record SubscriptionEndedEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    WelcomeEmailCompany Company) : IEmailModel;
