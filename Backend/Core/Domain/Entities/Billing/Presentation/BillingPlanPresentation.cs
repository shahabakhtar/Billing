using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanPresentation : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanApplicationId { get; set; }
    public int SortOrder { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>Bump when config shapes change.</summary>
    public int SchemaVersion { get; set; } = 1;
    /// <summary>Optimistic concurrency for the editor.</summary>
    public byte[] RowVersion { get; set; } = default!;

    public BillingPlanApplication PlanApplication { get; set; } = default!;
    public List<BillingPlanPresentationSection> Sections { get; set; } = new();
}
