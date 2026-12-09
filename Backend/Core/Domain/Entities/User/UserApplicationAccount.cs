using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>An organization user's account in one product, in one organization; active accounts are that organization's seats in the product. One person may have an account in several organizations of the same product. Never for system admins.</summary>
public class UserApplicationAccount : IEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public string ExternalUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }
    public Guid? DeactivatedBy { get; set; }
}
