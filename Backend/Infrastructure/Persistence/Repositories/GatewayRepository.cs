using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class GatewayRepository : GenericRepository<BillingGateway>, IGatewayRepository
{
    public GatewayRepository(BaseInjector<BillingGateway> baseInjector) : base(baseInjector)
    {
    }

    public async Task<GatewayDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var details = await _context.BillingGateways
            .AsNoTracking()
            .Where(gateway => gateway.Id == id)
            .Select(gateway => new GatewayDetailsDto
            {
                Id = gateway.Id,
                Code = gateway.Code,
                Name = gateway.Name,
                IsCash = gateway.IsCash,
                IsMerchantOfRecord = gateway.IsMerchantOfRecord,
                SupportsSubscriptions = gateway.SupportsSubscriptions,
                SupportsSeats = gateway.SupportsSeats,
                IsActive = gateway.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (details == null)
            return null;

        details.Regions = await _context.BillingRegionGateways
            .AsNoTracking()
            .Where(link => link.BillingGatewayId == id)
            .OrderBy(link => link.Region.Name)
            .Select(link => new GatewayRegionDto { RegionId = link.BillingRegionId, Name = link.Region.Name, IsEnabled = link.IsEnabled })
            .ToListAsync(cancellationToken);
        return details;
    }
}
