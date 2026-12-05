using Billing.Application.Common;
using Billing.Core.Domain.Entities;

namespace Billing.Infrastructure.Security;

public sealed class CurrentUser : ICurrentUser
{
    public Guid? UserId { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid? ServiceId { get; private set; }
    public Portal? Portal { get; private set; }
    public IReadOnlySet<string> Permissions { get; private set; } = new HashSet<string>();

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public void Populate(Guid? userId, Guid? tenantId, IEnumerable<string> permissions, Portal? portal = null, Guid? serviceId = null)
    {
        UserId = userId;
        TenantId = tenantId;
        ServiceId = serviceId;
        Portal = portal;
        Permissions = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
    }
}
