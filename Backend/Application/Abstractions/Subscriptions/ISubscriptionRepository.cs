using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface ISubscriptionRepository : IGenericRepository<TenantSubscription>
{
    /// <returns>False when someone else changed one of the records first; nothing is saved then.</returns>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts tracking new rows (and everything hanging off them); the next save inserts them.</summary>
    void TrackNew(IEnumerable<object> entities);

    /// <summary>Marks rows to be deleted by the next save.</summary>
    void Remove(IEnumerable<object> entities);

    /// <summary>Forgets every unsaved change, after a failure.</summary>
    void DiscardChanges();
}
