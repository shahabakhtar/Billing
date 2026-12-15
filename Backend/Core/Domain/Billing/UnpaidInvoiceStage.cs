using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>Where an unpaid invoice stands on a given day: the day after its due date it has expired.</summary>
public static class UnpaidInvoiceStage
{
    public static InvoiceStatus On(InvoiceStatus status, DateOnly dueOn, DateOnly today)
        => status is InvoiceStatus.Open or InvoiceStatus.Overdue && dueOn < today ? InvoiceStatus.Expired : status;
}
