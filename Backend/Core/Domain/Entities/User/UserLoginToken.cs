using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class UserLoginToken : ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public string LoginAccessToken { get; set; } = string.Empty;
    public InterfaceType Interface { get; set; }
    public int ExpiryInDays { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
}

public enum InterfaceType
{
    Web,
    Mobile
}
