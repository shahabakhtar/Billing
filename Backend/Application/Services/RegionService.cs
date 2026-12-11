using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>Regions group countries that share one currency and one price per plan. Regions are never deleted, only deactivated.</summary>
public sealed class RegionService
{
    public const int MaxPageSize = 100;

    // How far ahead the disable warning counts renewals; becomes a setting with the other day counts.
    public const int RenewalWarningDays = 14;

    private readonly IRegionRepository _regions;
    private readonly TimeProvider _clock;

    public RegionService(IRegionRepository regions, TimeProvider clock)
    {
        _regions = regions;
        _clock = clock;
    }

    public Task<PaginatedResponse<RegionOptionDto>> Lookup(PaginationRequest? request)
        => _regions.GetPaginatedListBySpec(MakeListSpecification(request), Page(request), region => new RegionOptionDto
        {
            Id = region.Id,
            Code = region.Code,
            Name = region.Name,
            Currency = region.Currency,
            IsActive = region.IsActive,
            IsDefault = region.IsDefault
        });

    public Task<PaginatedResponse<RegionDto>> GetList(PaginationRequest? request)
    {
        var specification = MakeListSpecification(request);
        specification.BindFilters(request?.Filters);
        specification.SortBy = request?.SortBy ?? "";
        specification.SortDescending = string.Equals(request?.SortMode, "desc", StringComparison.OrdinalIgnoreCase);
        return _regions.GetPaginatedListBySpec(specification, Page(request), region => new RegionDto
        {
            Id = region.Id,
            Code = region.Code,
            Name = region.Name,
            Currency = region.Currency,
            IsActive = region.IsActive,
            IsDefault = region.IsDefault,
            Countries = region.Countries
                .OrderBy(mapping => mapping.Country.Name)
                .Select(mapping => new CountryDto { Code = mapping.CountryCode, Name = mapping.Country.Name })
                .ToList(),
            Gateways = region.Gateways
                .OrderBy(link => link.SortOrder)
                .Select(link => new RegionGatewaySummaryDto
                {
                    GatewayId = link.BillingGatewayId,
                    Code = link.Gateway.Code,
                    Name = link.Gateway.Name,
                    IsCash = link.Gateway.IsCash,
                    IsEnabled = link.IsEnabled,
                    GatewayIsActive = link.Gateway.IsActive
                })
                .ToList(),
            HasOnlineGateway = region.Gateways.Any(link => !link.Gateway.IsCash),
            HasActiveOnlineGateway = region.Gateways.Any(link => !link.Gateway.IsCash && link.IsEnabled && link.Gateway.IsActive)
        });
    }

    public async Task<RegionDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);

    public Task<PaginatedResponse<CountryOptionDto>> LookupCountries(PaginationRequest? request, CancellationToken cancellationToken = default)
        => _regions.LookupCountriesAsync(request?.SearchTerm, Page(request, defaultSize: 50, maxSize: 300), cancellationToken);

    /// <summary>The region an organization in this country is priced in: its region when active, otherwise the default region.</summary>
    public Task<RegionOptionDto?> GetRegionForCountry(string countryCode, CancellationToken cancellationToken = default)
        => _regions.GetRegionForCountryAsync(countryCode, cancellationToken);

    public async Task<RegionDetailsDto> Create(SaveRegionRequest request, CancellationToken cancellationToken = default)
    {
        var region = new BillingRegion { Id = Guid.NewGuid(), CreatedAt = _clock.GetUtcNow().UtcDateTime };
        CopyRequestToRegion(region, request);
        await ThrowIfNameUsed(region.Name, null, cancellationToken);
        var cash = await _regions.GetCashGatewayAsync(cancellationToken);
        region.Gateways.Add(new BillingRegionGateway { Id = Guid.NewGuid(), BillingGatewayId = cash.Id, IsEnabled = true });

        // The first region becomes the default, so every country always has a region to fall back to.
        if (!await _regions.Any(other => other.IsDefault))
        {
            if (!region.IsActive)
                throw new UserVisibleException("The first region becomes the default, so it must be active.", key: nameof(SaveRegionRequest.IsActive));
            region.IsDefault = true;
        }

        // Two admins creating the same name at once can pick the same code; the unique code index
        // refuses the second, which then takes the next free suffix.
        var baseCode = RegionCode.FromName(region.Name);
        for (var attempt = 1; ; attempt++)
        {
            region.Code = RegionCode.FirstFree(baseCode, await _regions.GetCodesStartingWithAsync(baseCode, cancellationToken));
            var result = await _regions.SaveRegionAsync(region, isNew: true, cancellationToken);
            if (result == RegionSaveResult.Saved)
                break;
            if (result == RegionSaveResult.NameUsed)
                throw NameUsedError(region.Name);
            if (attempt == 3)
                throw new UserVisibleException("The region couldn't be saved. Try again.", key: nameof(SaveRegionRequest.Name));
        }

        return await Get(region.Id, cancellationToken);
    }

    public async Task<RegionDetailsDto> Update(Guid id, SaveRegionRequest request, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetBySpec(new RegionSpecification { Id = id, AsNoTracking = false }) ?? throw new NotFoundException("Region", id);

        if (region.IsDefault && !request.IsDefault)
            throw new UserVisibleException(
                $"{region.Name} is the default region. Make another region the default instead.", key: nameof(SaveRegionRequest.IsDefault));
        if (region.Currency != request.Currency && await _regions.HasPricesAsync(id, cancellationToken))
            throw new UserVisibleException(
                $"Plans are already priced in {region.Currency} in {region.Name}. Create a new region for another currency.",
                key: nameof(SaveRegionRequest.Currency));

        CopyRequestToRegion(region, request);
        await ThrowIfNameUsed(region.Name, id, cancellationToken);
        // The code was made from the first name and never changes, so only the name can clash.
        if (await _regions.SaveRegionAsync(region, isNew: false, cancellationToken) == RegionSaveResult.NameUsed)
            throw NameUsedError(region.Name);

        return await Get(id, cancellationToken);
    }

    /// <summary>Makes the region the only default. The previous default stops being default in the same save.</summary>
    public async Task<RegionDetailsDto> SetDefault(Guid id, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetBySpec(new RegionSpecification { Id = id, AsNoTracking = false }) ?? throw new NotFoundException("Region", id);
        if (region.IsDefault)
            return await Get(id, cancellationToken);
        if (!region.IsActive)
            throw new UserVisibleException("Switch the region on before making it the default.", key: nameof(SaveRegionRequest.IsDefault));

        region.IsDefault = true;
        await _regions.SaveRegionAsync(region, isNew: false, cancellationToken);
        return await Get(id, cancellationToken);
    }

    /// <summary>Whether another region already has this name, ignoring case and outer spaces. Pass the region being edited as exceptId.</summary>
    public async Task<RegionNameTakenDto> IsNameUsed(string? name, Guid? exceptId, CancellationToken cancellationToken = default)
        => new() { Taken = !string.IsNullOrWhiteSpace(name) && await _regions.IsNameUsedAsync(name, exceptId, cancellationToken) };

    public async Task<RegionDetailsDto> AddCountry(Guid id, AddRegionCountryRequest request, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var code = (request.CountryCode ?? string.Empty).Trim().ToUpperInvariant();

        if (code.Length == 0 || (await _regions.GetUnknownCountriesAsync([code], cancellationToken)).Count > 0)
            throw CountryError("Choose a country from the list.");
        if (region.Countries.Any(country => country.Code == code))
            throw CountryError($"{region.Countries.Single(country => country.Code == code).Name} is already in {region.Name}.");

        var taken = (await _regions.GetCountriesInOtherRegionsAsync(id, [code], cancellationToken)).FirstOrDefault();
        // A concurrent add can still win the race; the unique country index then refuses this one.
        if (taken != null || !await _regions.AddCountryAsync(id, code, cancellationToken))
        {
            taken ??= (await _regions.GetCountriesInOtherRegionsAsync(id, [code], cancellationToken)).FirstOrDefault();
            throw CountryError($"{taken?.Name ?? code} is already in {taken?.RegionName ?? "another region"}. Remove it there first.");
        }

        return await Get(id, cancellationToken);
    }

    public async Task<RegionDetailsDto> RemoveCountry(Guid id, string countryCode, CancellationToken cancellationToken = default)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        if (!await _regions.RemoveCountryAsync(id, code, cancellationToken))
            throw new NotFoundException("Country in region", code);

        return await Get(id, cancellationToken);
    }
    /// <summary>Moves a country into this region in one step, from whichever region holds it, so it never falls back to the default in between.</summary>
    public async Task<RegionDetailsDto> MoveCountry(Guid id, string countryCode, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var code = countryCode.Trim().ToUpperInvariant();

        if (code.Length == 0 || (await _regions.GetUnknownCountriesAsync([code], cancellationToken)).Count > 0)
            throw CountryError("Choose a country from the list.");
        if (region.Countries.Any(country => country.Code == code))
            throw CountryError($"{region.Countries.Single(country => country.Code == code).Name} is already in {region.Name}.");

        await _regions.MoveCountryAsync(id, code, cancellationToken);
        return await Get(id, cancellationToken);
    }

    /// <summary>
    /// What removing the country would affect, for the confirmation dialog. Warn only, never blocks.
    /// Not exposed yet: it is wired to the screen once renewals and plan changes exist.
    /// </summary>
    public async Task<CountryRemovalImpactDto> GetCountryRemovalImpact(Guid id, string countryCode, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var code = countryCode.Trim().ToUpperInvariant();
        if (region.Countries.All(country => country.Code != code))
            throw new NotFoundException("Country in region", code);

        return await _regions.GetCountryRemovalImpactAsync(id, code, BillingPeriod.Today(_clock), RenewalWarningDays, cancellationToken);
    }

    public Task<List<GatewayDto>> GetAllGateways(CancellationToken cancellationToken = default)
        => _regions.GetAllGatewaysAsync(cancellationToken);

    /// <summary>Attaches a gateway at the end of the checkout order. A gateway switched off in code can't be attached.</summary>
    public async Task<RegionDetailsDto> AttachGateway(Guid id, AttachRegionGatewayRequest request, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var gateway = (await _regions.GetGatewaysAsync([request.GatewayId], cancellationToken)).SingleOrDefault()
            ?? throw GatewayError("Choose a gateway from the list.");

        if (region.Gateways.Any(link => link.GatewayId == gateway.Id))
            throw GatewayError($"{gateway.Name} is already attached to {region.Name}.");
        if (!gateway.IsActive)
            throw GatewayError($"{gateway.Name} is switched off and can't be attached.");
        if (gateway.IsCash && !request.IsEnabled)
            throw CashAlwaysOnError();

        if (!await _regions.AddGatewayAsync(id, gateway.Id, request.IsEnabled, cancellationToken))
            throw GatewayError($"{gateway.Name} is already attached to {region.Name}.");

        return await Get(id, cancellationToken);
    }

    /// <summary>Cash can never be detached, nor a gateway that any plan price in the region lists (it can only be disabled).</summary>
    public async Task<RegionDetailsDto> DetachGateway(Guid id, Guid gatewayId, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var link = region.Gateways.FirstOrDefault(link => link.GatewayId == gatewayId)
            ?? throw new NotFoundException("Region gateway", gatewayId);

        if (link.IsCash)
            throw CashAlwaysOnError();
        if (link.PriceCount > 0)
            throw GatewayError(
                $"{link.Name} is used by {link.PriceCount} plan {(link.PriceCount == 1 ? "price" : "prices")} in {region.Name}. It can't be detached; you can only disable it.");

        await _regions.RemoveGatewayAsync(id, gatewayId, cancellationToken);
        return await Get(id, cancellationToken);
    }

    /// <summary>Enables or disables an attached gateway. Cash stays enabled. Call the impact check first to warn the admin.</summary>
    public async Task<RegionDetailsDto> SetGatewayEnabled(
        Guid id, Guid gatewayId, SetRegionGatewayEnabledRequest request, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var link = region.Gateways.FirstOrDefault(link => link.GatewayId == gatewayId)
            ?? throw new NotFoundException("Region gateway", gatewayId);

        if (link.IsCash && !request.IsEnabled)
            throw CashAlwaysOnError();

        await _regions.SetGatewayEnabledAsync(id, gatewayId, request.IsEnabled, cancellationToken);
        return await Get(id, cancellationToken);
    }

    /// <summary>Sets the checkout order; the list must name every attached gateway once.</summary>
    public async Task<RegionDetailsDto> ReorderGateways(Guid id, ReorderRegionGatewaysRequest request, CancellationToken cancellationToken = default)
    {
        var region = await _regions.GetRegionDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Region", id);
        var ids = request.GatewayIds ?? [];
        var attached = region.Gateways.Select(link => link.GatewayId).ToHashSet();

        if (ids.Count != attached.Count || ids.Distinct().Count() != ids.Count || !ids.All(attached.Contains))
            throw new UserVisibleException("List every gateway attached to the region once.", key: nameof(ReorderRegionGatewaysRequest.GatewayIds));

        await _regions.ReorderGatewaysAsync(id, ids, cancellationToken);
        return await Get(id, cancellationToken);
    }

    /// <summary>What disabling the gateway in the region would affect, for the confirmation dialog. Never blocks.</summary>
    public async Task<GatewayImpactDto> GetGatewayImpact(Guid id, Guid gatewayId, CancellationToken cancellationToken = default)
    {
        var link = (await _regions.GetRegionGatewaysAsync(id, cancellationToken)).FirstOrDefault(link => link.BillingGatewayId == gatewayId)
            ?? throw new NotFoundException("Region gateway", gatewayId);

        return await _regions.GetGatewayImpactAsync(id, link.Gateway, BillingPeriod.Today(_clock), RenewalWarningDays, cancellationToken);
    }

    private static UserVisibleException CountryError(string message)
        => new(message, key: nameof(AddRegionCountryRequest.CountryCode));

    private static UserVisibleException GatewayError(string message)
        => new(message, key: nameof(AttachRegionGatewayRequest.GatewayId));

    private static UserVisibleException CashAlwaysOnError()
        => new("Cash is always available in every region. It can't be detached or disabled.", key: nameof(AttachRegionGatewayRequest.GatewayId));

    private static void CopyRequestToRegion(BillingRegion region, SaveRegionRequest request)
    {
        region.Name = request.Name.Trim();
        region.Currency = request.Currency;
        region.IsActive = request.IsActive;
        region.IsDefault = request.IsDefault;
    }

    private async Task ThrowIfNameUsed(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await _regions.IsNameUsedAsync(name, exceptId, cancellationToken))
            throw NameUsedError(name);
    }

    private static UserVisibleException NameUsedError(string name)
        => new($"A region called {name} already exists.", key: nameof(SaveRegionRequest.Name));


    private static RegionSpecification MakeListSpecification(PaginationRequest? request) => new()
    {
        SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm
    };

    private static PaginationRequest Page(PaginationRequest? request, int defaultSize = 10, int maxSize = MaxPageSize) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? defaultSize, 1, maxSize)
    };
}
