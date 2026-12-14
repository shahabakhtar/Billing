namespace Billing.Application.Emails;

/// <summary>
/// Tells the organization's owner a payment was recorded; the paid invoice's PDF is attached. Template:
/// Infrastructure/Emails/Templates/PaymentReceived.razor.
/// </summary>
public sealed record PaymentReceivedEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    DateOnly PaidOn,
    string? Reference,
    DateOnly PeriodStart,
    DateOnly PeriodLastDay,
    bool TrialEnded,
    string? ExtrasNote,
    WelcomeEmailCompany Company) : IEmailModel;
