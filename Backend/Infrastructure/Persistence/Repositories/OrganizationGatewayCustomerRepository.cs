using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class OrganizationGatewayCustomerRepository : GenericRepository<OrganizationGatewayCustomer>, IOrganizationGatewayCustomerRepository
{
    public OrganizationGatewayCustomerRepository(BaseInjector<OrganizationGatewayCustomer> baseInjector) : base(baseInjector)
    {
    }

    public Task<OrganizationGatewayCustomer?> GetByOrganizationAndGatewayAsync(Guid organizationId, Guid gatewayId, CancellationToken ct = default)
        => _context.OrganizationGatewayCustomers
            .FirstOrDefaultAsync(c => c.OrganizationId == organizationId && c.BillingGatewayId == gatewayId, ct);

    public async Task SaveAsync(OrganizationGatewayCustomer customer, CancellationToken ct = default)
    {
        _context.OrganizationGatewayCustomers.Add(customer);
        await _context.SaveChangesAsync(ct);
    }
}
