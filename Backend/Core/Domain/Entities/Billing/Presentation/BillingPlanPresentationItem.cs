using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Core.Domain.Entities.Billing;

public enum PresentationContentType
{
    Heading = 1,
    Text,
    BulletList,
    Divider,
    Icon,
    Badge = 20,
    Highlight,
    Callout,
    PromoBanner,
    Image,
    Feature = 40,
    FeatureList,
    FeatureGroup,
    FeatureComparison,
    IncludedIndicator,
    Statistic = 60,
    Quota,
    UsageLimit,
    UsersIncluded,
    StorageLimit
}

public class BillingPlanPresentationItem : IEntity
{
    public Guid Id { get; set; }
    public Guid SectionId { get; set; }
    /// <summary>Set when this item sits inside a group (e.g. a Feature inside a FeatureGroup). Null for top-level items.</summary>
    public Guid? ParentItemId { get; set; }
    /// <summary>Only for entitlement-bound types. Display value always comes from BillingPlanFeature (same plan version + same ApplicationFeatureId).</summary>
    public Guid? ApplicationFeatureId { get; set; }
    public int SortOrder { get; set; }
    public PresentationContentType ContentType { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    /// <summary>jsonb – serialized <see cref="ItemConfiguration"/> (polymorphic by contentType).</summary>
    public string Configuration { get; set; } = "{}";
    public bool IsHighlighted { get; set; }
    public bool IsVisible { get; set; } = true;

    public BillingPlanPresentationSection Section { get; set; } = default!;
    public ApplicationFeature? ApplicationFeature { get; set; }
    public BillingPlanPresentationItem? Parent { get; set; }
    /// <summary>Items whose ParentItemId is this item, ordered by SortOrder. Not stored in Configuration.</summary>
    public List<BillingPlanPresentationItem> Children { get; set; } = new();
}
