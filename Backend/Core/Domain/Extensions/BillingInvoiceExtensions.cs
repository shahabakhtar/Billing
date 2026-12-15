using Billing.Core.Domain.Billing;

namespace Billing.Core.Domain.Entities.Billing;

public static class BillingInvoiceExtensions
{
    /// <summary>A renewal keeps its invoice's dates, since it can only be paid by its due date; anything else starts on the payment date.</summary>
    public static (DateOnly Start, DateOnly End) PeriodWhenPaidOn(this BillingInvoice invoice, DateOnly paidOn)
        => invoice.Kind == InvoiceKind.Renewal
            ? (invoice.PeriodStart, invoice.PeriodEnd)
            : (paidOn, BillingPeriod.NextStart(paidOn, invoice.IntervalSnapshot));
}
