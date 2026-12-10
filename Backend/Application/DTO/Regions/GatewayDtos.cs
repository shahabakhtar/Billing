namespace Billing.Application.DTO;

/// <summary>A payment gateway. Gateways are defined in code and are read-only here.</summary>
public sealed class GatewayDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCash { get; set; }
    public bool IsMerchantOfRecord { get; set; }
    public bool SupportsSubscriptions { get; set; }
    public bool SupportsSeats { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>A gateway with the regions that offer it, for the read-only details window.</summary>
public sealed class GatewayDetailsDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCash { get; set; }
    public bool IsMerchantOfRecord { get; set; }
    public bool SupportsSubscriptions { get; set; }
    public bool SupportsSeats { get; set; }
    public bool IsActive { get; set; }
    public List<GatewayRegionDto> Regions { get; set; } = [];
}

public sealed class GatewayRegionDto
{
    public Guid RegionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
}

/// <summary>A gateway as the regions list shows it: a capsule, green when customers can use it.</summary>
public sealed class RegionGatewaySummaryDto
{
    public Guid GatewayId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCash { get; set; }
    public bool IsEnabled { get; set; }
    public bool GatewayIsActive { get; set; }
}

public sealed class RegionGatewayDto
{
    public Guid GatewayId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCash { get; set; }

    // False when the gateway is switched off in code; checkout then hides it whatever the region says.
    public bool GatewayIsActive { get; set; }
    public bool IsEnabled { get; set; }
    public int SortOrder { get; set; }

    // Plan prices in this region that list the gateway; while above 0 it can be disabled but not detached.
    public int PriceCount { get; set; }
}

public sealed class AttachRegionGatewayRequest
{
    public Guid GatewayId { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class SetRegionGatewayEnabledRequest
{
    public bool IsEnabled { get; set; }
}

public sealed class ReorderRegionGatewaysRequest
{
    /// <summary>Every attached gateway once, in checkout order.</summary>
    public List<Guid> GatewayIds { get; set; } = [];
}

/// <summary>What disabling a gateway in a region would affect. A warning only; disabling is never blocked.</summary>
public sealed class GatewayImpactDto
{
    public Guid GatewayId { get; set; }
    public string GatewayName { get; set; } = string.Empty;

    // Payments started on this gateway that the gateway has not confirmed yet; its confirmation is still processed after disabling.
    public int PaymentsInProgress { get; set; }
    public int UnpaidInvoices { get; set; }
    public int RenewalsDueSoon { get; set; }
    public int RenewalsWindowDays { get; set; }

    // Disabling leaves the region with no enabled online gateway: customers can then only pay in cash.
    public bool IsLastOnlineGateway { get; set; }
    public int PriceCount { get; set; }
}
