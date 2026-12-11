using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository : GenericRepository<TenantSubscription>, ISubscriptionRepository
{
    public SubscriptionRepository(BaseInjector<TenantSubscription> baseInjector) : base(baseInjector)
    {
    }
}
