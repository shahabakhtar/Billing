using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>Our own company, shown as the seller on invoices. One row, edited by admins.</summary>
public class CompanyProfile : IEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
    public Guid? AddressId { get; set; }
    public Address? Address { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public uint Version { get; set; }
}
