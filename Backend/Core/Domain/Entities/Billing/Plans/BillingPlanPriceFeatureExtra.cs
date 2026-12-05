using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanPriceFeatureExtra : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public Guid BillingFeatureId { get; set; }
    public decimal ExtraUnitAmount { get; set; }
}
