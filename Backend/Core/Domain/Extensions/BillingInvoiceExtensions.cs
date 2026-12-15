using Billing.Core.Domain.Billing;

namespace Billing.Core.Domain.Entities.Billing;

public static class BillingInvoiceExtensions
{
    /// <summary>A renewal paid by its due date keeps its dates (the cycle started when the last one ended); anything else starts on the payment date.</summary>
    public static (DateOnly Start, DateOnly End) PeriodWhenPaidOn(this BillingInvoice invoice, DateOnly paidOn)
        => invoice.Kind == InvoiceKind.Renewal && paidOn <= invoice.DueOn
            ? (invoice.PeriodStart, invoice.PeriodEnd)
            : (paidOn, BillingPeriod.NextStart(paidOn, invoice.IntervalSnapshot));
}
