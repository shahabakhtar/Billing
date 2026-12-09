using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Places a country in a region. A country is in at most one region; countries in none use the default region.</summary>
public class BillingCountry : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; } = null!;
    public string CountryCode { get; set; } = string.Empty;
    public Country Country { get; set; } = null!;
}
