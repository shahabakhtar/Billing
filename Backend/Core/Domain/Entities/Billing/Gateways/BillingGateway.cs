using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingGateway : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool SupportsSeats { get; set; }
    public bool IsMerchantOfRecord { get; set; }
    public bool SupportsSubscriptions { get; set; }
    public bool IsCash { get; set; }
    public bool IsActive { get; set; } = true;
}
