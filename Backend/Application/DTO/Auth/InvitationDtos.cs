using Billing.Core.Domain.Entities;

namespace Billing.Application.DTO;

public sealed class InvitationDto
{
    public string FirstName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}

public sealed class AcceptInvitationRequest
{
    public string Token { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class AcceptInvitationResponse
{
    public string Email { get; set; } = string.Empty;
}

public sealed class InvitationTokenInfo
{
    public Guid TokenId { get; set; }
    public Guid UserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Portal Portal { get; set; }
    public AuthStatus UserStatus { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
