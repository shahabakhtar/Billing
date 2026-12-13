using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IRegionRepository : IGenericRepository<BillingRegion>
{
    Task<RegionDetailsDto?> GetRegionDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>World countries for the picker, by name, with the region each is in now.</summary>
    Task<PaginatedResponse<CountryOptionDto>> LookupCountriesAsync(string? searchTerm, PaginationRequest page, CancellationToken cancellationToken = default);

    Task<bool> HasPricesAsync(Guid regionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the region when it is new, makes it the only default when it is marked default, and saves. Saves nothing
    /// when its code or name clashes with another region's, and says which.
    /// </summary>
    Task<RegionSaveResult> SaveRegionAsync(BillingRegion region, bool isNew, CancellationToken cancellationToken = default);

    /// <summary>Whether another region has this name, ignoring case.</summary>
    Task<bool> IsNameUsedAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Existing codes that start with the prefix, so a new code can take the next free suffix.</summary>
    Task<List<string>> GetCodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>Codes among <paramref name="countryCodes"/> that are not world countries.</summary>
    Task<List<string>> GetUnknownCountriesAsync(IReadOnlyCollection<string> countryCodes, CancellationToken cancellationToken = default);

    /// <summary>Countries among <paramref name="countryCodes"/> that are in a region other than <paramref name="regionId"/>.</summary>
    Task<List<CountryOptionDto>> GetCountriesInOtherRegionsAsync(Guid regionId, IReadOnlyCollection<string> countryCodes, CancellationToken cancellationToken = default);

    /// <summary>Adds the country to the region; false, saving nothing, when it is already in a region.</summary>
    Task<bool> AddCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default);

    /// <summary>False when the country is not in the region.</summary>
    Task<bool> RemoveCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default);

    /// <summary>Moves the country into the region in one step, taking it out of any other region; adds it when it is in none.</summary>
    Task MoveCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default);

    Task<CountryRemovalImpactDto> GetCountryRemovalImpactAsync(
        Guid regionId, string countryCode, DateOnly today, int renewalWindowDays, CancellationToken cancellationToken = default);

    Task<List<GatewayDto>> GetAllGatewaysAsync(CancellationToken cancellationToken = default);

    Task<List<BillingGateway>> GetGatewaysAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<BillingGateway> GetCashGatewayAsync(CancellationToken cancellationToken = default);

    Task<List<BillingRegionGateway>> GetRegionGatewaysAsync(Guid regionId, CancellationToken cancellationToken = default);

    /// <summary>Attaches the gateway last in the checkout order; false, saving nothing, when it is already attached.</summary>
    Task<bool> AddGatewayAsync(Guid regionId, Guid gatewayId, bool isEnabled, CancellationToken cancellationToken = default);

    Task RemoveGatewayAsync(Guid regionId, Guid gatewayId, CancellationToken cancellationToken = default);

    Task SetGatewayEnabledAsync(Guid regionId, Guid gatewayId, bool isEnabled, CancellationToken cancellationToken = default);

    /// <summary>Sets each attached gateway's checkout order to its position in <paramref name="gatewayIds"/>.</summary>
    Task ReorderGatewaysAsync(Guid regionId, IReadOnlyList<Guid> gatewayIds, CancellationToken cancellationToken = default);

    Task<GatewayImpactDto> GetGatewayImpactAsync(
        Guid regionId, BillingGateway gateway, DateOnly today, int renewalWindowDays, CancellationToken cancellationToken = default);

    /// <summary>The country's active region, otherwise the default region; null when neither exists.</summary>
    Task<RegionOptionDto?> GetRegionForCountryAsync(string countryCode, CancellationToken cancellationToken = default);

    /// <summary>The country's name; null when the code is not a known country.</summary>
    Task<string?> GetCountryNameAsync(string countryCode, CancellationToken cancellationToken = default);
}

public enum RegionSaveResult
{
    Saved,
    CodeUsed,
    NameUsed
}
