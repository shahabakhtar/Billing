using Billing.Core.Domain.Entities;

namespace Billing.Application.Emails;

/// <summary>
/// Welcomes a new organization's owner: the plan, what it includes, the trial and the first invoice, whose PDF is
/// attached. No sign-in link while organization users have nowhere to sign in. Template:
/// Infrastructure/Emails/Templates/OrganizationWelcome.razor.
/// </summary>
public sealed record OrganizationWelcomeEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string IntervalName,
    string RegionName,
    IReadOnlyList<WelcomeEmailApplication> Applications,
    string? ExtrasNote,
    DateOnly? TrialEndsOn,
    string InvoiceNumber,
    string Amount,
    bool IsPaid,
    DateOnly DueOn,
    DateOnly PayableUntil,
    DateOnly Today,
    WelcomeEmailCompany Company) : IEmailModel;

/// <param name="Summary">What the plan gives in this application, e.g. "10 users (+5 on order), 20 projects, leaves".</param>
public sealed record WelcomeEmailApplication(string Name, string Summary);

/// <summary>Our company, for "how to pay" and the footer. Empty values are left out.</summary>
public sealed record WelcomeEmailCompany(string Name, string Email, string PhoneNumber, string Address)
{
    /// <param name="company">Null until the company profile has been filled in; every value is then empty.</param>
    public static WelcomeEmailCompany From(CompanyProfile? company)
    {
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        return new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address);
    }
}
