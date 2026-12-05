using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanPriceGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; } = null!;
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; } = null!;
}
