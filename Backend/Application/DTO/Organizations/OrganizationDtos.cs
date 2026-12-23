using Billing.Application.Pagination;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class CreateOrganizationRequest
{
    public string Name { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Website { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public CompanySize? CompanySize { get; set; }
    public Industry? Industry { get; set; }
    public ReferralSource? ReferralSource { get; set; }
    public OrganizationAddressRequest? Address { get; set; }
    public OrganizationOwnerRequest Owner { get; set; } = new();
    public Guid PlanId { get; set; }
    /// <summary>Extras bought on the first invoice, usable once it is paid.</summary>
    public List<OrganizationExtraRequest> Extras { get; set; } = [];
}

public sealed class OrganizationAddressRequest
{
    public string? Line1 { get; set; }
    public string? Line2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
}

public sealed class OrganizationOwnerRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public sealed class OrganizationExtraRequest
{
    public Guid ApplicationFeatureId { get; set; }
    public int Quantity { get; set; }
}

public sealed class CreatedOrganizationDto
{
    public Guid Id { get; set; }
    /// <summary>The plan includes Company Suits, so the organization is being created there in the background.</summary>
    public bool SuitesSetupQueued { get; set; }
    public string Slug { get; set; } = string.Empty;
    public Guid OwnerUserId { get; set; }
    public Guid SubscriptionId { get; set; }
    public SubscriptionStatus SubscriptionStatus { get; set; }
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceStatus InvoiceStatus { get; set; }
    public Currency Currency { get; set; }
    public decimal InvoiceTotal { get; set; }
    public DateOnly DueOn { get; set; }
}

/// <summary>The plans an admin may give a new organization in this country: on sale with an active Cash price in its region.</summary>
public sealed class OrganizationPlanOptionsDto(List<OrganizationPlanOptionDto> items, int totalItems, int pageNumber, int pageSize)
    : PaginatedResponse<OrganizationPlanOptionDto>(items, totalItems, pageNumber, pageSize)
{
    public RegionOptionDto Region { get; set; } = new();
}

public sealed class OrganizationPlanOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsPublic { get; set; }
    public bool IsUnrestricted { get; set; }
    public int TrialDays { get; set; }
    public SeatBillingModel SeatBillingModel { get; set; }
    public Guid PriceId { get; set; }
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public string GatewayName { get; set; } = string.Empty;
    public bool IsCash { get; set; }
    public List<OrganizationPlanApplicationDto> Applications { get; set; } = [];
}

public sealed class OrganizationPlanApplicationDto
{
    public Guid ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<OrganizationPlanFeatureDto> Features { get; set; } = [];
}

public sealed class OrganizationPlanFeatureDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; }
    /// <summary>Price of one extra unit; null when the feature sells no extras.</summary>
    public decimal? ExtraPackAmount { get; set; }
}

public sealed class ChoosePlanRequest
{
    public Guid PlanId { get; set; }
    public List<OrganizationExtraRequest> Extras { get; set; } = [];
    public string? Reason { get; set; }
}

public sealed class ChoosePlanResultDto
{
    public Guid SubscriptionId { get; set; }
    public SubscriptionStatus SubscriptionStatus { get; set; }
    public bool IsCurrent { get; set; }
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceKind InvoiceKind { get; set; }
    public InvoiceStatus InvoiceStatus { get; set; }
    public Currency Currency { get; set; }
    public decimal InvoiceTotal { get; set; }
    public DateOnly DueOn { get; set; }
}

public sealed class FitCheckRequest
{
    public Guid PlanId { get; set; }
    public List<OrganizationExtraRequest> Extras { get; set; } = [];
}

/// <summary>One message for each limit the current usage does not fit in. Empty when the plan fits.</summary>
public sealed class FitCheckResultDto
{
    public List<string> Errors { get; set; } = [];
}

/// <summary>What changing plan would credit from the current subscription, before anything is submitted.</summary>
public sealed class UnusedAmountPreviewDto
{
    public Currency? Currency { get; set; }
    public decimal Total { get; set; }
    public List<UnusedAmountLineDto> Lines { get; set; } = [];
}

public sealed class UnusedAmountLineDto
{
    public string Description { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceKind InvoiceKind { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodLastDay { get; set; }
    public decimal Amount { get; set; }
    public int RemainingDays { get; set; }
    public int PeriodDays { get; set; }
    public decimal Credit { get; set; }
}
