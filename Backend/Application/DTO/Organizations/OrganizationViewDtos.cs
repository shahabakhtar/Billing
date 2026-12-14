using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class OrganizationListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public string CountryName { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public string? OwnerEmail { get; set; }
    public OrganizationSubscriptionSummaryDto? Subscription { get; set; }
}

/// <summary>The current subscription as the list and the page header show it.</summary>
public sealed class OrganizationSubscriptionSummaryDto
{
    public Guid Id { get; set; }
    public SubscriptionStatus Status { get; set; }
    public Guid PlanId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public bool IsUnrestricted { get; set; }
    public string RegionName { get; set; } = string.Empty;
    public DateTime? TrialEndsAt { get; set; }
    public DateOnly CurrentPeriodStart { get; set; }
    public DateOnly CurrentPeriodLastDay { get; set; }
    /// <summary>The oldest unpaid invoice's due date, or the renewal date when nothing is owed.</summary>
    public DateOnly? NextDate { get; set; }
}

public sealed class OrganizationDetailsDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? TrialUsedAt { get; set; }
    public string LegalName { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string CountryName { get; set; } = string.Empty;
    public string? Address { get; set; }
    public CompanySize? CompanySize { get; set; }
    public Industry? Industry { get; set; }
    public ReferralSource? ReferralSource { get; set; }
    public Currency? Currency { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public string DateFormat { get; set; } = string.Empty;
    public List<OrganizationUserDto> Users { get; set; } = [];
    public OrganizationSubscriptionDto? Subscription { get; set; }
    public OrganizationNextInvoiceDto? NextInvoice { get; set; }
    public int InvoiceCount { get; set; }
    public List<OrganizationApplicationDto> Applications { get; set; } = [];
}

public sealed class OrganizationUserDto
{
    public Guid Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsOwner { get; set; }
    public DateTime AddedAt { get; set; }
}

public sealed class OrganizationSubscriptionDto
{
    public Guid Id { get; set; }
    public SubscriptionStatus Status { get; set; }
    public Guid PlanId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public bool IsUnrestricted { get; set; }
    public int VersionNumber { get; set; }
    public BillingInterval Interval { get; set; }
    public string RegionName { get; set; } = string.Empty;
    public string GatewayName { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public DateTime StartedAt { get; set; }
    public DateOnly CurrentPeriodStart { get; set; }
    public DateOnly CurrentPeriodLastDay { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public List<OrganizationSubscriptionApplicationDto> Applications { get; set; } = [];
}

/// <summary>An application of the subscription's own copy of the plan.</summary>
public sealed class OrganizationSubscriptionApplicationDto
{
    public Guid ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<OrganizationSubscriptionFeatureDto> Features { get; set; } = [];
}

public sealed class OrganizationSubscriptionFeatureDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string Name { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public bool IsUnlimited { get; set; }
    public int? Quantity { get; set; }
    /// <summary>Extras on unpaid invoices: not usable yet.</summary>
    public int PendingExtra { get; set; }
    /// <summary>Extras already paid for and usable.</summary>
    public int ActiveExtra { get; set; }
    public int MaxAdditionalQuantity { get; set; }
    public int AdditionalQuantityStep { get; set; }
    public string? PendingInvoiceNumber { get; set; }
}

public sealed class OrganizationNextInvoiceDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public Currency Currency { get; set; }
    public decimal Total { get; set; }
    public DateOnly DueOn { get; set; }
}

public sealed class OrganizationApplicationDto
{
    public Guid ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool InPlan { get; set; }
    /// <summary>The organization's id in the product; empty until the products are connected.</summary>
    public string? ExternalOrganizationId { get; set; }
}

public sealed class OrganizationInvoiceDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }
    public decimal Total { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodLastDay { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateOnly DueOn { get; set; }
    public DateOnly PayableUntil { get; set; }
}

/// <summary>An invoice exactly as it was issued, for the view-only modal.</summary>
public sealed class OrganizationInvoiceDetailsDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }
    public decimal Total { get; set; }
    public decimal AmountDue { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public string GatewayName { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodLastDay { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateOnly DueOn { get; set; }
    public DateOnly PayableUntil { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public string SellerName { get; set; } = string.Empty;
    public string SellerAddress { get; set; } = string.Empty;
    public string SellerEmail { get; set; } = string.Empty;
    public string PayerName { get; set; } = string.Empty;
    public string PayerAddress { get; set; } = string.Empty;
    public string PayerEmail { get; set; } = string.Empty;
    public List<OrganizationInvoiceLineDto> Lines { get; set; } = [];
}

public sealed class OrganizationInvoiceLineDto
{
    public InvoiceLineType LineType { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodLastDay { get; set; }
}

public enum OwnerEmailStatus
{
    Free = 0,
    OrganizationUser = 1,
    Admin = 2
}

public sealed class OwnerEmailCheckDto
{
    public OwnerEmailStatus Status { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    /// <summary>How many organizations this person already owns.</summary>
    public int OwnedOrganizations { get; set; }
}
