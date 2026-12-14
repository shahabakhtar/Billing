using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>Where an unpaid First or Renewal invoice stands on a given day.</summary>
public static class UnpaidInvoiceStage
{
    // A payment made on the last payable day can still be recorded for this long before the invoice expires.
    public const int RecordingBufferDays = 3;

    /// <summary>Invoices due before this date have expired.</summary>
    public static DateOnly ExpiredIfDueBefore(DateOnly today)
        => today.AddDays(-(BillingPeriod.PayableDaysAfterDue + RecordingBufferDays));

    public static InvoiceStatus On(InvoiceStatus status, DateOnly dueOn, DateOnly today)
    {
        if (status is not (InvoiceStatus.Open or InvoiceStatus.Overdue))
            return status;
        if (dueOn < ExpiredIfDueBefore(today))
            return InvoiceStatus.Expired;
        return dueOn < today ? InvoiceStatus.Overdue : status;
    }
}
