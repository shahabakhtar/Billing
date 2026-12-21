namespace Billing.Application.Emails;

/// <summary>
/// An unpaid Cash invoice, sent again by an admin: how to pay, with its PDF attached.
/// Template: Infrastructure/Emails/Templates/CashInvoice.razor.
/// </summary>
public sealed record CashInvoiceEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    DateOnly DueOn,
    WelcomeEmailCompany Company) : IEmailModel;
