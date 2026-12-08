using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>A postal address shared by organizations, the company profile and later users. Invoices copy it as text.</summary>
public class Address : IEntity
{
    public Guid Id { get; set; }
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }
    public Country? Country { get; set; }
}
