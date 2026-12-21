using System.Text.Json.Serialization;
using Billing.Application.Pagination;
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
    public SubscriptionCancellationReason? CancellationReason { get; set; }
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
    public InvoiceKind Kind { get; set; }
    public Currency Currency { get; set; }
    public decimal Total { get; set; }
    public DateOnly DueOn { get; set; }
}

public sealed class OrganizationApplicationDto
{
    public Guid ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool InPlan { get; set; }
    /// <summary>The organization's id in the product; empty until it is linked.</summary>
    public string? ExternalOrganizationId { get; set; }
    /// <summary>Only Company Suits can be linked for now.</summary>
    public bool CanLink { get; set; }
    public DateTime? LinkedAt { get; set; }
    public DateTime? SyncedAt { get; set; }
    public DateTime? SyncFailedAt { get; set; }
}

public class OrganizationInvoiceDto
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
    public string GatewayCode { get; set; } = string.Empty;
    public string GatewayName { get; set; } = string.Empty;
    [JsonIgnore]
    public BillingInterval Interval { get; set; }
    [JsonIgnore]
    public Guid? GatewayId { get; set; }
}

/// <summary>An invoice exactly as it was issued, for the view-only modal. The words are the PDF's own.</summary>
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
    public string StatusLabel { get; set; } = string.Empty;
    public string KindLabel { get; set; } = string.Empty;
    public string RegionCode { get; set; } = string.Empty;
    public List<string> Applications { get; set; } = [];
    public DateTime? StartedAt { get; set; }
    public string PayWith { get; set; } = string.Empty;
    public string HowToPay { get; set; } = string.Empty;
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
    public string? PeriodText { get; set; }
}

public enum LedgerEntryType
{
    /// <summary>An invoice was issued.</summary>
    Invoice = 0,
    /// <summary>A payment was received.</summary>
    Payment = 1,
    /// <summary>An unpaid invoice was cancelled or expired: it is no longer owed.</summary>
    Closed = 2
}

public sealed class LedgerEntryDto
{
    public LedgerEntryType Type { get; set; }
    public DateTime Date { get; set; }
    public string What { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    /// <summary>The invoice total on an Invoice entry; empty otherwise.</summary>
    public decimal? Invoiced { get; set; }
    /// <summary>The amount received on a Payment entry; empty otherwise.</summary>
    public decimal? Paid { get; set; }
    /// <summary>What the organization owed once this entry happened, counting every earlier entry.</summary>
    public decimal BalanceOwed { get; set; }
}

/// <summary>The ledger page plus the totals over the whole history, whatever the filters.</summary>
public sealed class OrganizationLedgerDto : PaginatedResponse<LedgerEntryDto>
{
    public OrganizationLedgerDto(List<LedgerEntryDto> items, int totalItems, int pageNumber, int pageSize)
        : base(items, totalItems, pageNumber, pageSize)
    {
    }

    public Currency? Currency { get; set; }
    public decimal TotalInvoiced { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal BalanceOwed { get; set; }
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
