using Billing.Core.Domain.Entities;

namespace Billing.Application.DTO;

public sealed class AuthRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}

public sealed class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    public UserAuthResponse User { get; set; } = new();
}

public sealed class UserAuthResponse
{
    public Guid Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? RoleName { get; set; }
    public string DefaultLoginPage { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public List<string> Permissions { get; set; } = [];
    public Guid? RoleId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public Portal Portal { get; set; }
}

public sealed class LoginContext
{
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public sealed class LoginSession
{
    public Guid UserId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public Portal Portal { get; set; }
    public AuthStatus AuthStatus { get; set; }
    public IReadOnlyList<string> Permissions { get; set; } = [];
}
