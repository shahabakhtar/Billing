using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface ISubscriptionRepository : IGenericRepository<TenantSubscription>
{
}
