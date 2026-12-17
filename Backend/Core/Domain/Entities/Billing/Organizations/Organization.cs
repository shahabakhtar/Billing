using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class Organization : IEntity
{
    public static readonly Guid DefaultOrganizationId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    /// <summary>Set when the organization starts its one trial.</summary>
    public DateTime? TrialUsedAt { get; set; }

    public OrganizationDetail? Detail { get; set; }
    public OrganizationSettings? Settings { get; set; }
    public List<OrganizationApplication> Applications { get; set; } = [];

    public string? PolarCustomerId { get; set; }
    public string? StripeCustomerId { get; set; }
}
