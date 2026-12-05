using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class UsageCounter : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string FeatureCode { get; set; } = string.Empty;
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public decimal Used { get; set; }
}
