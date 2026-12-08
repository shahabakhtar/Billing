using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>An organization user's account in one product; active accounts are that product's seats. Never for system admins.</summary>
public class UserApplicationAccount : IEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public string ExternalUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }
    public Guid? DeactivatedBy { get; set; }
}
