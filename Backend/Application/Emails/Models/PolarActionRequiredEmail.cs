namespace Billing.Application.Emails;

/// <summary>
/// Sent when the bank must confirm an off-session charge. The link is Polar's portal page for that order.
/// Template: Infrastructure/Emails/Templates/PolarActionRequired.razor.
/// </summary>
public sealed record PolarActionRequiredEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    DateOnly DueOn,
    string ActionUrl,
    WelcomeEmailCompany Company) : IEmailModel;
