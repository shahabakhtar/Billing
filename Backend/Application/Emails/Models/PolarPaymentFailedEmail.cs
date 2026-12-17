namespace Billing.Application.Emails;

/// <summary>
/// Sent when a saved-card renewal charge is declined. The Pay now link retries on our payment page.
/// Template: Infrastructure/Emails/Templates/PolarPaymentFailed.razor.
/// </summary>
public sealed record PolarPaymentFailedEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    DateOnly DueOn,
    string PayNowUrl,
    WelcomeEmailCompany Company) : IEmailModel;
