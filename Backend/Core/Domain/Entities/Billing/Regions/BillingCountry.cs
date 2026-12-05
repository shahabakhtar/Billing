using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingCountry : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingRegionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? CountryCode { get; set; }
    public Country? Country { get; set; }
    public bool IsActive { get; set; } = true;
}
