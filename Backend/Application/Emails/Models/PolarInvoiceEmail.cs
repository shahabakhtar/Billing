namespace Billing.Application.Emails;

/// <summary>
/// Sent to the organization owner when a Polar invoice is issued. Contains a Pay now link to our own pay page.
/// Template: Infrastructure/Emails/Templates/PolarInvoice.razor.
/// </summary>
public sealed record PolarInvoiceEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    DateOnly DueOn,
    string PayNowUrl,
    WelcomeEmailCompany Company) : IEmailModel;
