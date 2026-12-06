using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

/// <summary>
/// A single-use code emailed to a user so they can do one thing: accept an invitation, reset a password, confirm a new
/// email. Only the SHA-256 of the code is stored. A token is open while it is unused, not revoked and not expired.
/// </summary>
public class UserActionToken : IEntity, ILogCreated
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public UserActionTokenPurpose Purpose { get; set; }

    /// <summary>Lower-case hex SHA-256 of the code; the code itself is never stored.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    /// <summary>When the code was used; a used code never works again.</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>When the code was cancelled without being used, for example because a new one was sent.</summary>
    public DateTime? RevokedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Who caused the code to be sent; null when the user asked for it themselves.</summary>
    public Guid? CreatedBy { get; set; }
}

public enum UserActionTokenPurpose
{
    Invitation = 1,
    PasswordReset = 2,
    EmailChange = 3
}
