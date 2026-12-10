using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class RegionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
    public List<CountryDto> Countries { get; set; } = [];

    // In checkout order.
    public List<RegionGatewaySummaryDto> Gateways { get; set; } = [];

    // For the "no online gateway" warnings on the regions list.
    public bool HasOnlineGateway { get; set; }
    public bool HasActiveOnlineGateway { get; set; }
}

public sealed class RegionDetailsDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }

    // Once a plan is priced in the region its currency can't change.
    public bool HasPrices { get; set; }
    public List<CountryDto> Countries { get; set; } = [];
    public List<RegionGatewayDto> Gateways { get; set; } = [];
}

public sealed class RegionOptionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
}

public sealed class CountryDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>A country for the region picker, with the region it is in now, if any.</summary>
public sealed class CountryOptionDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? RegionId { get; set; }
    public string? RegionName { get; set; }
}

public sealed class SaveRegionRequest
{
    public string Name { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
}

/// <summary>Whether another region already has this name, ignoring case and surrounding spaces.</summary>
public sealed class RegionNameTakenDto
{
    public bool Taken { get; set; }
}

public sealed class AddRegionCountryRequest
{
    public string CountryCode { get; set; } = string.Empty;
}

/// <summary>What removing a country from a region would affect. Built now; the confirmation dialog will call it once renewals exist. Never blocks.</summary>
public sealed class CountryRemovalImpactDto
{
    public string CountryCode { get; set; } = string.Empty;
    public string CountryName { get; set; } = string.Empty;
    public string RegionName { get; set; } = string.Empty;
    /// <summary>The default region the country falls back to; null when there is none.</summary>
    public RegionOptionDto? FallbackRegion { get; set; }
    /// <summary>The country is in the default region already, so removing it changes nothing.</summary>
    public bool FallsBackToSameRegion { get; set; }
    public int Organizations { get; set; }
    public int CurrentSubscriptions { get; set; }
    public int RenewalsDueSoon { get; set; }
    public int RenewalsWindowDays { get; set; }
    /// <summary>Current subscriptions whose plan has no active price in the fallback region: they would not renew.</summary>
    public int SubscriptionsWithoutFallbackPrice { get; set; }
}
