using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Entities.Billing;

public class BillingPlanPresentation : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public Guid ApplicationId { get; set; }
    public int SortOrder { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>Bump when config shapes change.</summary>
    public int SchemaVersion { get; set; } = 1;
    /// <summary>Optimistic concurrency for the editor.</summary>
    public byte[] RowVersion { get; set; } = default!;

    public BillingPlanVersion BillingPlanVersion { get; set; } = default!;
    public Application Application { get; set; } = default!;
    public List<BillingPlanPresentationSection> Sections { get; set; } = new();
}
