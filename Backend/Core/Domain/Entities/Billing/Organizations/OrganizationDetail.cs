using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Entities.Billing;

public class OrganizationDetail : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Guid? OwnerUserId { get; set; }
    public User? OwnerUser { get; set; }

    public string LegalName { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;

    public Guid? AddressId { get; set; }
    public Address? Address { get; set; }

    public Guid? BillingCountryId { get; set; }
    public BillingCountry? BillingCountry { get; set; }

    public string LogoUrl { get; set; } = string.Empty;
    public string DefaultLanguage { get; set; } = string.Empty;
}
