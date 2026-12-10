using Billing.Application.DTO;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IGatewayRepository : IGenericRepository<BillingGateway>
{
    /// <summary>The gateway with every region it is attached to, by region name.</summary>
    Task<GatewayDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default);
}
