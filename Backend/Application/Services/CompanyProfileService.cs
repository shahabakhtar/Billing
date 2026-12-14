using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Application.Validation;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

/// <summary>Our company's details as the seller. Each invoice copies them when it is issued.</summary>
public sealed class CompanyProfileService
{
    private readonly ICompanyProfileRepository _profiles;
    private readonly IRegionRepository _regions;
    private readonly IUserRepository _users;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public CompanyProfileService(
        ICompanyProfileRepository profiles, IRegionRepository regions, IUserRepository users, ICurrentUser currentUser, TimeProvider clock)
    {
        _profiles = profiles;
        _regions = regions;
        _users = users;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<CompanyProfileDto> Get(CancellationToken cancellationToken = default)
    {
        var profile = await _profiles.GetProfileAsync(cancellationToken);
        if (profile == null)
            return new CompanyProfileDto();

        var updatedBy = profile.UpdatedBy == null
            ? null
            : await _users.GetBySpec(new UserSpecification { Id = profile.UpdatedBy, IgnoreQueryFilters = true }, user => user.FirstName + " " + user.LastName);
        return new CompanyProfileDto
        {
            IsFilledIn = true,
            Name = profile.Name,
            LegalName = profile.LegalName,
            RegistrationNumber = profile.RegistrationNumber,
            Email = profile.Email,
            PhoneNumber = profile.PhoneNumber,
            Website = profile.Website,
            Address = profile.Address == null
                ? null
                : new CompanyAddressDto
                {
                    Line1 = profile.Address.Line1,
                    Line2 = profile.Address.Line2,
                    City = profile.Address.City,
                    State = profile.Address.State,
                    PostalCode = profile.Address.PostalCode,
                    CountryCode = profile.Address.CountryCode,
                    CountryName = profile.Address.Country?.Name
                },
            UpdatedAt = profile.UpdatedAt,
            UpdatedByName = updatedBy?.Trim(),
            RowVersion = profile.Version
        };
    }

    public async Task<CompanyProfileDto> Save(SaveCompanyProfileRequest request, CancellationToken cancellationToken = default)
    {
        var countryCode = await FindCountry(request, cancellationToken);
        var profile = await _profiles.GetProfileToEditAsync(cancellationToken);
        var isNew = profile == null;
        if (profile != null && request.RowVersion == null)
            throw ChangedByAnotherAdmin();

        profile ??= new CompanyProfile { Id = Guid.NewGuid() };
        profile.Name = request.Name.Trim();
        profile.LegalName = Clean(request.LegalName);
        profile.RegistrationNumber = Clean(request.RegistrationNumber);
        profile.Email = request.Email.Trim();
        profile.PhoneNumber = Clean(request.PhoneNumber);
        profile.Website = Clean(request.Website);
        profile.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        profile.UpdatedBy = _currentUser.UserId;

        var address = request.Address;
        if (SaveCompanyProfileRequestValidator.HasAddress(address))
        {
            profile.Address ??= new Address { Id = Guid.NewGuid() };
            profile.Address.Line1 = Clean(address!.Line1);
            profile.Address.Line2 = NullIfEmpty(address.Line2);
            profile.Address.City = Clean(address.City);
            profile.Address.State = NullIfEmpty(address.State);
            profile.Address.PostalCode = NullIfEmpty(address.PostalCode);
            profile.Address.CountryCode = countryCode;
        }
        else
        {
            // The old address row stays: issued invoices copied its text, nothing points back at it.
            profile.AddressId = null;
            profile.Address = null;
        }

        if (!await _profiles.SaveProfileAsync(profile, isNew, request.RowVersion, cancellationToken))
            throw ChangedByAnotherAdmin();
        return await Get(cancellationToken);
    }

    private async Task<string?> FindCountry(SaveCompanyProfileRequest request, CancellationToken cancellationToken)
    {
        var code = request.CountryCode?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code) || !SaveCompanyProfileRequestValidator.HasAddress(request.Address))
            return null;
        return code.Length == 2 && await _regions.GetCountryNameAsync(code, cancellationToken) != null
            ? code
            : throw new UserVisibleException("Choose a country from the list.", key: nameof(SaveCompanyProfileRequest.CountryCode));
    }

    private static UserVisibleException ChangedByAnotherAdmin()
        => new("Someone else changed the company profile. Reload it and try again.", key: nameof(SaveCompanyProfileRequest.RowVersion));

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
