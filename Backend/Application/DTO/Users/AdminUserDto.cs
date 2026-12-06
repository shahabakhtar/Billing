using Billing.Core.Domain.Entities;

namespace Billing.Application.DTO;

/// <summary>An admin user of the billing system as the admin portal sees it. Never carries secrets.</summary>
public sealed class AdminUserDto
{
    public Guid Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Avatar { get; set; } = string.Empty;
    public string TimeZone { get; set; } = string.Empty;
    public AuthStatus Status { get; set; }

    /// <summary>Set only while <see cref="Status"/> is Locked.</summary>
    public LockReason? LockReason { get; set; }

    /// <summary>Set only while <see cref="Status"/> is Locked.</summary>
    public DateTime? LockedAt { get; set; }

    /// <summary>When the invitation link stops working; set only while <see cref="Status"/> is Invited.</summary>
    public DateTime? InviteExpiresAt { get; set; }

    public Guid? RoleId { get; set; }
    public string? RoleName { get; set; }
    public bool IsSuper { get; set; }
    public DateTime? LastLogin { get; set; }

    public string FullName => string.Join(" ", new[] { FirstName, LastName }.Where(name => !string.IsNullOrEmpty(name)));
}
