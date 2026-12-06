namespace Billing.Application.DTO;

public abstract class AdminProfileRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string? LastName { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? PhoneNumber { get; set; }

    /// <summary>IANA time zone such as Asia/Karachi; empty means UTC.</summary>
    public string? TimeZone { get; set; }
}

public sealed class CreateAdminUserRequest : AdminProfileRequest
{
    public Guid RoleId { get; set; }
    public string? Note { get; set; }
}

public sealed class ChangeAdminRoleRequest
{
    public Guid RoleId { get; set; }
}

public sealed class UpdateAdminUserRequest : AdminProfileRequest
{
    /// <summary>One of <see cref="Core.Domain.Entities.AvatarColors.All"/>.</summary>
    public string Color { get; set; } = string.Empty;
}
