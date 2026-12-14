namespace Billing.Application.DTO;

public sealed class CompanyProfileDto
{
    /// <summary>False until the profile has been saved once.</summary>
    public bool IsFilledIn { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
    public CompanyAddressDto? Address { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
    public uint? RowVersion { get; set; }
}

public sealed class CompanyAddressDto
{
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }
}

public sealed class SaveCompanyProfileRequest
{
    public string Name { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Website { get; set; }
    public OrganizationAddressRequest? Address { get; set; }
    public string? CountryCode { get; set; }
    public uint? RowVersion { get; set; }
}
