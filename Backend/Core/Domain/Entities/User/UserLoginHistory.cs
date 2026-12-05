using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class UserLoginHistory : ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public DateTime LoginTime { get; set; }
    public DateTime? LogoutTime { get; set; }
    public bool IsFailedLogin { get; set; }
    public string IPAddress { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string BrowserDetails { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
}
