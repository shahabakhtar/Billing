using Billing.Application.Helpers;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Emails;

/// <summary>
/// Tells the organization's owner their renewal invoice is ready; its PDF is attached. Template:
/// Infrastructure/Emails/Templates/RenewalInvoice.razor.
/// </summary>
public sealed record RenewalInvoiceEmail(
    string FirstName,
    string OrganizationName,
    string PlanName,
    string IntervalName,
    string InvoiceNumber,
    string Amount,
    bool IsPaid,
    DateOnly PeriodStart,
    DateOnly PeriodLastDay,
    DateOnly DueOn,
    DateOnly PayableUntil,
    string? ExtrasNote,
    string? PriceNote,
    WelcomeEmailCompany Company) : IEmailModel
{
    public static RenewalInvoiceEmail From(
        string firstName, string organizationName, BillingPlan plan, TenantSubscription previous,
        RenewalSubscription.Result built, WelcomeEmailCompany company)
    {
        var invoice = built.Invoice;
        var before = previous.PlanPrice;
        var extras = invoice.Lines.Where(line => line.LineType == InvoiceLineType.ExtraUnits).ToList();
        var priceNote = before != null && (before.Amount != built.Subscription.PlanPrice!.Amount || before.Currency != invoice.Currency)
            ? $"The plan price changed from {CurrencyRules.Format(before.Amount, before.Currency)} to {CurrencyRules.Format(built.Subscription.PlanPrice.Amount, invoice.Currency)}."
            : null;
        return new RenewalInvoiceEmail(
            firstName,
            organizationName,
            plan.Name,
            plan.Interval == BillingInterval.Yearly ? "Yearly" : "Monthly",
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            invoice.Status == InvoiceStatus.Paid,
            built.Terms.PeriodStart,
            BillingPeriod.LastDay(built.Terms.PeriodEnd),
            built.Terms.DueOn,
            built.Terms.PayableUntil,
            extras.Count == 0 ? null : $"The invoice includes {string.Join(" and ", extras.Select(line => $"{line.Quantity} {line.Description}"))}.",
            priceNote,
            company);
    }
}
