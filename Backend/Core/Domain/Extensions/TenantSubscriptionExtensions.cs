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
}
