namespace Billing.Core.Domain.Entities.Billing;

public static class TenantSubscriptionExtensions
{
    public static void Cancel(this TenantSubscription subscription, SubscriptionCancellationReason reason, DateTime now)
    {
        subscription.Status = SubscriptionStatus.Cancelled;
        subscription.CancellationReason = reason;
        subscription.CancelledAt = now;
        subscription.IsCurrent = false;
        subscription.EndedAt = now;
        subscription.UpdatedAt = now;
    }

    /// <summary>Cancels the subscription together with every open invoice and pending extra it still has; needs them loaded.</summary>
    public static void CancelWithOpenInvoicesAndExtras(this TenantSubscription subscription, SubscriptionCancellationReason reason, string statusReason, DateTime now)
    {
        subscription.Cancel(reason, now);
        foreach (var invoice in subscription.Invoices.Where(invoice => invoice.Status is InvoiceStatus.Open or InvoiceStatus.Overdue))
        {
            invoice.Status = InvoiceStatus.Cancelled;
            invoice.CancelledAt = now;
            invoice.StatusReason = statusReason;
        }
        foreach (var extra in subscription.FeatureAdjustments.Where(extra => extra.Status != FeatureAdjustmentStatus.Cancelled))
        {
            extra.Status = FeatureAdjustmentStatus.Cancelled;
            extra.CancelledAt = now;
        }
    }

    /// <summary>Cancels every open Extras invoice and the extras waiting for it; the subscription carries on. Needs both loaded.</summary>
    public static void CancelOpenExtrasInvoices(this TenantSubscription subscription, string statusReason, DateTime now)
    {
        foreach (var invoice in subscription.Invoices.Where(invoice =>
                     invoice.Kind == InvoiceKind.Extras && invoice.Status is InvoiceStatus.Open or InvoiceStatus.Overdue))
        {
            invoice.Status = InvoiceStatus.Cancelled;
            invoice.CancelledAt = now;
            invoice.StatusReason = statusReason;
            subscription.CancelWaitingExtras(invoice.Id, now);
        }
    }

    public static void CancelWaitingExtras(this TenantSubscription subscription, Guid invoiceId, DateTime now)
    {
        foreach (var extra in subscription.FeatureAdjustments.Where(extra =>
                     extra.BillingInvoiceId == invoiceId && extra.Status == FeatureAdjustmentStatus.PendingPayment))
        {
            extra.Status = FeatureAdjustmentStatus.Cancelled;
            extra.CancelledAt = now;
        }
    }
}
