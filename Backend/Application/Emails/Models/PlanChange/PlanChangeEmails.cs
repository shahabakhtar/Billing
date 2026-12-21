using Billing.Application.Helpers;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Emails;


public sealed record PlanChangedEmail(PlanChangeDetails Details) : IEmailModel;
public sealed record PlanChangedPayOnlineEmail(PlanChangeDetails Details, string PayNowUrl) : IEmailModel;
public sealed record PlanChangedPayCashEmail(PlanChangeDetails Details) : IEmailModel;
public sealed record SubscriptionRestartedEmail(PlanChangeDetails Details, string? PayNowUrl) : IEmailModel;

/// <summary>
/// Tells the billing team (the company profile email) that an organization changed plan or restarted. Unlike the
/// customer's emails it carries the reason and who made the change. Template: PlanChange/PlanChangeTeam.razor.
/// </summary>
public sealed record PlanChangeTeamEmail(
    PlanChangeDetails Details,
    string? FromPlanName,
    string ChangedBy,
    string Reason,
    string PaymentMethod,
    string OrganizationUrl) : IEmailModel
{
    public bool IsRestart => FromPlanName == null;
}

public sealed record PlanChangeDetails(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string InvoiceNumber,
    string Amount,
    string? CreditUsed,
    bool IsPaid,
    DateOnly PeriodStart,
    DateOnly PeriodLastDay,
    DateOnly DueOn,
    WelcomeEmailCompany Company)
{
    public static PlanChangeDetails From(
        string firstName, string organizationName, TenantSubscription subscription, BillingInvoice invoice, WelcomeEmailCompany company)
    {
        var credit = -invoice.Lines.Where(line => line.LineType == InvoiceLineType.Credit).Sum(line => line.LineTotal);
        return new PlanChangeDetails(
            firstName,
            organizationName,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            credit > 0 ? CurrencyRules.Format(credit, invoice.Currency) : null,
            invoice.Status == InvoiceStatus.Paid,
            subscription.CurrentPeriodStart,
            BillingPeriod.LastDay(subscription.CurrentPeriodEnd),
            invoice.DueOn,
            company);
    }
}
