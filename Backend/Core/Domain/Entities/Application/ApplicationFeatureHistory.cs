using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>One time a feature was disabled or enabled, by an admin or automatically. Never edited or deleted.</summary>
public class ApplicationFeatureHistory : IEntity
{
    public Guid Id { get; set; }
    public Guid ApplicationFeatureId { get; set; }
    public ApplicationFeature ApplicationFeature { get; set; } = null!;
    public ApplicationFeatureChange Change { get; set; }
    public FeatureDisabledReason? Reason { get; set; }
    public string? Message { get; set; }
    public DateTime? Until { get; set; }
    /// <summary>The admin. Empty only for <see cref="ApplicationFeatureChange.EnabledAutomatically"/>.</summary>
    public Guid? ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
}
