using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface ISubscriptionRepository : IGenericRepository<TenantSubscription>
{
    /// <returns>False when someone else changed one of the records first; nothing is saved then.</returns>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts tracking a renewal's new subscription and invoice; the next save stores them.</summary>
    void TrackNew(TenantSubscription subscription, BillingInvoice invoice);

    /// <summary>Forgets every unsaved change, after a failure.</summary>
    void DiscardChanges();
}
