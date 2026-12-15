using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>How a new subscription starts and when its first invoice is due (see "Trial" in the roadmap).</summary>
public sealed record FirstInvoiceTerms(
    SubscriptionStatus SubscriptionStatus,
    InvoiceStatus InvoiceStatus,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly DueOn,
    DateOnly PayableUntil,
    DateOnly? TrialEndsOn)
{
    public static FirstInvoiceTerms For(DateOnly today, BillingInterval interval, int trialDays, decimal total)
    {
        // Nothing to pay counts as paid on the spot, which also ends any trial that day.
        if (total == 0)
            return Starting(today, interval, SubscriptionStatus.Active, InvoiceStatus.Paid, today, null);

        if (trialDays > 0)
        {
            var trialEnd = today.AddDays(trialDays);
            return Starting(trialEnd, interval, SubscriptionStatus.Trialing, InvoiceStatus.Open, trialEnd, trialEnd);
        }

        return Starting(today, interval, SubscriptionStatus.Pending, InvoiceStatus.Open, today.AddDays(BillingPeriod.DaysToPay), null);
    }

    private static FirstInvoiceTerms Starting(
        DateOnly start, BillingInterval interval, SubscriptionStatus subscription, InvoiceStatus invoice, DateOnly dueOn, DateOnly? trialEndsOn)
        => new(subscription, invoice, start, BillingPeriod.NextStart(start, interval), dueOn,
            BillingPeriod.PayableUntil(dueOn), trialEndsOn);
}
