using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class SuitesOrganizationListDto
{
    public List<SuitesOrganizationItemDto> Items { get; set; } = [];
    public int TotalItems { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
}

public sealed class SuitesOrganizationItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? OwnerName { get; set; }
    public string? OwnerEmail { get; set; }
    /// <summary>The billing organization it is linked to, if any.</summary>
    public Guid? LinkedOrganizationId { get; set; }
    public string? LinkedOrganizationName { get; set; }
}

public sealed class SuitesOrganizationsRequest
{
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

/// <summary>A Company Suits organization's usage against this organization's plan, and whether it can be linked.</summary>
public sealed class SuitesUsageDto
{
    /// <summary>The subscription that would be sent to Company Suits; empty when there is none.</summary>
    public SubscriptionStatus? Status { get; set; }
    public bool CanLink { get; set; }
    /// <summary>Why it can't be linked. Empty when it can.</summary>
    public List<string> Problems { get; set; } = [];
    public List<SuitesFeatureUsageDto> Features { get; set; } = [];
}

/// <summary>One feature Company Suits counts. Included and Max are empty for an unlimited feature or one the plan leaves out.</summary>
public sealed class SuitesFeatureUsageDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Used { get; set; }
    public int? Included { get; set; }
    /// <summary>Included plus every extra the plan sells.</summary>
    public int? Max { get; set; }
    public bool IsUnlimited { get; set; }
    public bool InPlan { get; set; }
    public bool Fits { get; set; }
}

public sealed class SuitesLinkRequest
{
    public string SuitesOrganizationId { get; set; } = string.Empty;
}

public sealed class SuitesSyncResultDto
{
    public bool Synced { get; set; }
    public DateTime? SyncedAt { get; set; }
}
