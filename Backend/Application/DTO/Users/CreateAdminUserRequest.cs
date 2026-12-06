namespace Billing.Application.DTO;

/// <summary>Invites a new admin user to the billing system.</summary>
public sealed class CreateAdminUserRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string? LastName { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? PhoneNumber { get; set; }

    /// <summary>IANA time zone such as Asia/Karachi; empty means UTC.</summary>
    public string? TimeZone { get; set; }

    /// <summary>A role of the System portal.</summary>
    public Guid RoleId { get; set; }

    /// <summary>Optional personal note shown in the invitation email.</summary>
    public string? Note { get; set; }
}
