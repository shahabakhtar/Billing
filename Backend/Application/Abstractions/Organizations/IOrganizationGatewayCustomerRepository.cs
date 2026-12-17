using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IOrganizationGatewayCustomerRepository : IGenericRepository<OrganizationGatewayCustomer>
{
    Task<OrganizationGatewayCustomer?> GetByOrganizationAndGatewayAsync(Guid organizationId, Guid gatewayId, CancellationToken ct = default);
    Task SaveAsync(OrganizationGatewayCustomer customer, CancellationToken ct = default);
}
