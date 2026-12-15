using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository : GenericRepository<TenantSubscription>, ISubscriptionRepository
{
    private readonly AppDbContext _context;

    public SubscriptionRepository(BaseInjector<TenantSubscription> baseInjector, AppDbContext context) : base(baseInjector)
    {
        _context = context;
    }

    public void TrackNew(IEnumerable<object> entities) => _context.AddRange(entities);

    public void Remove(IEnumerable<object> entities) => _context.RemoveRange(entities);

    public void DiscardChanges() => _context.ChangeTracker.Clear();

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
