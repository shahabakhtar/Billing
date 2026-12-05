using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum SectionLayoutType
{
    Vertical = 1,
    Horizontal,
    Grid,
    TwoColumn,
    Card
}

public class BillingPlanPresentationSection : IEntity
{
    public Guid Id { get; set; }
    public Guid PresentationId { get; set; }
    public int SortOrder { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public SectionLayoutType LayoutType { get; set; } = SectionLayoutType.Vertical;
    /// <summary>jsonb – serialized <see cref="SectionConfiguration"/>.</summary>
    public string Configuration { get; set; } = "{}";
    public bool IsVisible { get; set; } = true;

    public BillingPlanPresentation Presentation { get; set; } = default!;
    public List<BillingPlanPresentationItem> Items { get; set; } = new();
}
