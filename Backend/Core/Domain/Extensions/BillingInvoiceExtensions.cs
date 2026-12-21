using Billing.Core.Domain.Billing;

namespace Billing.Core.Domain.Entities.Billing;

public static class BillingInvoiceExtensions
{
    /// <summary>
    /// A renewal keeps its invoice's dates, since it can only be paid by its due date. Extras start on the payment
    /// date and end with the period they were bought for. Anything else starts a full period on the payment date.
    /// </summary>
    public static (DateOnly Start, DateOnly End) PeriodWhenPaidOn(this BillingInvoice invoice, DateOnly paidOn)
        => invoice.Kind switch
        {
            InvoiceKind.Renewal => (invoice.PeriodStart, invoice.PeriodEnd),
            InvoiceKind.Extras => (paidOn, invoice.PeriodEnd),
            _ => (paidOn, BillingPeriod.NextStart(paidOn, invoice.IntervalSnapshot))
        };
}
