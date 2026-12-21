namespace Billing.Application.Emails;

/// <summary>An Extras invoice for the owner. With a pay link it is paid online; without one, by bank transfer or cash.</summary>
public sealed record ExtrasInvoiceEmail(
    string FirstName,
    string OrganizationName,
    string InvoiceNumber,
    string Amount,
    string Extras,
    DateOnly PayableUntil,
    DateOnly PeriodLastDay,
    string? PayNowUrl,
    WelcomeEmailCompany Company) : IEmailModel;
