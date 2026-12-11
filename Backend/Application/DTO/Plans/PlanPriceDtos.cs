using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

/// <summary>The prices step: the plan's prices, and the regions, gateways and features to choose from.</summary>
public sealed class PlanPricesDto
{
    public Guid PlanId { get; set; }
    public BillingPlanVersionStatus Status { get; set; }
    public bool IsActive { get; set; }
    public uint RowVersion { get; set; }

    // Every price row, newest first within each region and gateway; switched-off and replaced rows included.
    public List<PlanPriceDto> Prices { get; set; } = [];

    // Active regions with their enabled gateways, in checkout order: the only places a price can be set.
    public List<PlanPriceRegionDto> Regions { get; set; } = [];

    // Features of the plan that sell extras: each price needs one extra price for each of them.
    public List<PlanExtraFeatureDto> ExtraFeatures { get; set; } = [];
}

public sealed class PlanPriceDto
{
    public Guid Id { get; set; }
    public Guid RegionId { get; set; }
    public string RegionName { get; set; } = string.Empty;
    public Guid GatewayId { get; set; }
    public string GatewayName { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }

    // The older row this one replaced when its amount was changed.
    public Guid? ReplacedPriceId { get; set; }

    // A newer row replaced this one, so it can't be switched on again.
    public bool IsReplaced { get; set; }
    public List<PlanPriceExtraDto> Extras { get; set; } = [];
}

public sealed class PlanPriceExtraDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string ApplicationName { get; set; } = string.Empty;
    public string FeatureName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public sealed class PlanPriceRegionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public bool IsDefault { get; set; }
    public List<PlanPriceGatewayDto> Gateways { get; set; } = [];
}

public sealed class PlanPriceGatewayDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCash { get; set; }
}

public sealed class PlanExtraFeatureDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string ApplicationName { get; set; } = string.Empty;
    public string FeatureName { get; set; } = string.Empty;
    public int AdditionalQuantityStep { get; set; }
    public int MaxAdditionalQuantity { get; set; }
}

/// <summary>What switching a price off would affect, for the warning before it.</summary>
public sealed class PlanPriceSwitchOffImpactDto
{
    // The plan is active and this is the default region's last active price.
    public bool IsLastActivePriceInDefaultRegion { get; set; }
    public int CurrentSubscriptionsInRegion { get; set; }
    public int CurrentSubscriptionsOnThisPrice { get; set; }
}

/// <summary>The whole prices step of a draft. Replaces what was saved before.</summary>
public sealed class SavePlanPricesRequest
{
    public List<SavePlanPriceRequest> Prices { get; set; } = [];

    // The rowVersion the admin loaded. Left out, the save is not checked against other admins' changes.
    public uint? RowVersion { get; set; }
}

public class SavePlanPriceRequest
{
    public Guid RegionId { get; set; }
    public Guid GatewayId { get; set; }
    public decimal Amount { get; set; }
    public List<SavePlanPriceExtraRequest> Extras { get; set; } = [];
}

/// <summary>A price for a new region or gateway on a published plan.</summary>
public sealed class AddPlanPriceRequest : SavePlanPriceRequest
{
    public uint? RowVersion { get; set; }
}

/// <summary>New amounts for a price of a published plan. The old row is kept, switched off.</summary>
public sealed class ChangePlanPriceRequest
{
    public decimal Amount { get; set; }
    public List<SavePlanPriceExtraRequest> Extras { get; set; } = [];
    public uint? RowVersion { get; set; }
}

public sealed class SavePlanPriceExtraRequest
{
    public Guid ApplicationFeatureId { get; set; }
    public decimal Amount { get; set; }
}
