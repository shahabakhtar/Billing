using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum BillingInterval
{
    Monthly = 0,
    Yearly = 1
}

public class BillingPlan : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BillingInterval Interval { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsPublic { get; set; }
    /// <summary>The internal plan (see UnrestrictedPlan). Kept by the seeder; no admin can change, switch off or delete it.</summary>
    public bool IsUnrestricted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<BillingPlanVersion> Versions { get; set; } = [];

    public uint Version { get; set; }
}
