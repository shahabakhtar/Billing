using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingRegionGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; } = null!;
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; } = null!;
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}
