using System.ComponentModel.DataAnnotations.Schema;
using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class User : IEntity
{
    public Guid Id { get; set; }
    public Portal Portal { get; set; } = Portal.System;
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public bool EmailConfirmed { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Avatar { get; set; } = string.Empty;
    public string TimeZone { get; set; } = "UTC";
    public DateTime? LastLogin { get; set; }
    public Guid? RoleId { get; set; }
    public Role? Role { get; set; }
    public AuthStatus AuthStatus { get; set; } = AuthStatus.Invited;

    /// <summary>Wrong passwords in a row since the last successful sign-in.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>When the account was locked; null while it is not locked.</summary>
    public DateTime? LockedAt { get; set; }

    /// <summary>Why the account is locked; null while it is not locked.</summary>
    public LockReason? LockReason { get; set; }

    public bool IsSuper { get; set; }

    /// <summary>Set with <see cref="AuthStatus.Deleted"/>; the status is what every check uses.</summary>
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    /// <summary>Single-use codes sent to this user (invitations, password resets, email changes).</summary>
    public List<UserActionToken> ActionTokens { get; set; } = [];

    [NotMapped]
    public string? Token { get; set; }

    [NotMapped]
    public string FullName => string.Join(" ", new[] { FirstName, LastName }.Where(name => !string.IsNullOrEmpty(name)));
}
