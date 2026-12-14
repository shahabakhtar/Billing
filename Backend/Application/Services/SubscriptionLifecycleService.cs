using Billing.Application.Abstractions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>Moves unpaid invoices and their subscriptions on as their dates pass (see "Renewal and non-payment").</summary>
public class SubscriptionLifecycleService
{
    private readonly ISubscriptionRepository _subscriptions;
    private readonly TimeProvider _clock;

    public SubscriptionLifecycleService(ISubscriptionRepository subscriptions, TimeProvider clock)
    {
        _subscriptions = subscriptions;
        _clock = clock;
    }

    /// <summary>Safe to run as often as wanted. Returns how many subscriptions changed.</summary>
    public async Task<int> MoveUnpaidInvoices(CancellationToken cancellationToken = default)
    {
        var today = BillingPeriod.Today(_clock);
        var ids = await _subscriptions.GetListBySpec(
            new SubscriptionSpecification { IsCurrent = true, InvoiceToMoveOn = today, IgnoreQueryFilters = true },
            subscription => subscription.Id);

        var changed = 0;
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
            {
                Id = id,
                IgnoreQueryFilters = true,
                IncludeUnpaidInvoices = true,
                IncludeExtras = true,
                AsNoTracking = false
            });
            if (subscription == null)
                continue;

            Move(subscription, today);
            // A payment recorded in the same moment wins; the next run looks again.
            if (await _subscriptions.TrySaveChangesAsync(cancellationToken))
                changed++;
        }
        return changed;
    }

    private void Move(TenantSubscription subscription, DateOnly today)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        foreach (var invoice in subscription.Invoices.Where(invoice => invoice.Kind is InvoiceKind.First or InvoiceKind.Renewal))
        {
            var status = UnpaidInvoiceStage.On(invoice.Status, invoice.DueOn, today);
            if (status == invoice.Status)
                continue;

            invoice.Status = status;
            subscription.UpdatedAt = now;
            if (status == InvoiceStatus.Expired)
                Cancel(subscription, invoice, now);
            else if (subscription.Status is SubscriptionStatus.Trialing or SubscriptionStatus.Grace)
                subscription.Status = SubscriptionStatus.Pending;
        }
    }

    private static void Cancel(TenantSubscription subscription, BillingInvoice invoice, DateTime now)
    {
        subscription.Status = SubscriptionStatus.Cancelled;
        subscription.CancellationReason = SubscriptionCancellationReason.NotPaid;
        subscription.CancelledAt = now;
        subscription.IsCurrent = false;
        subscription.EndedAt = now;

        foreach (var extra in subscription.FeatureAdjustments.Where(extra =>
                     extra.BillingInvoiceId == invoice.Id && extra.Status == FeatureAdjustmentStatus.PendingPayment))
        {
            extra.Status = FeatureAdjustmentStatus.Cancelled;
            extra.CancelledAt = now;
        }
    }
}
