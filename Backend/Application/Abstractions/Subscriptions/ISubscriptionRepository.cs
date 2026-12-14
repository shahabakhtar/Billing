using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface ISubscriptionRepository : IGenericRepository<TenantSubscription>
{
    /// <returns>False when someone else changed one of the records first; nothing is saved then.</returns>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);
}
