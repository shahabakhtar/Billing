using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>
/// An organization's account in one product. Not tenant-filtered: products look it up by their own id before any
/// tenant is known. Being inactive only takes access away; access itself comes from the subscription.
/// </summary>
public class OrganizationApplication : IEntity
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public string ExternalOrganizationId { get; set; } = string.Empty;
    /// <summary>When it was linked.</summary>
    public DateTime ProvisionedAt { get; set; }
    /// <summary>The admin who linked it; empty for links made before linking was possible.</summary>
    public Guid? LinkedBy { get; set; }
    /// <summary>When the product last read the subscription after billing asked it to.</summary>
    public DateTime? SyncedAt { get; set; }
    /// <summary>When billing last asked the product to read the subscription and it did not answer.</summary>
    public DateTime? SyncFailedAt { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }
    public Guid? DeactivatedBy { get; set; }
    public string? DeactivationReason { get; set; }
}
