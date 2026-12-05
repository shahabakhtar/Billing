using Billing.Core.Domain.Entities;

namespace Billing.Application.Common;

public interface ICurrentUser
{
    Guid? UserId { get; }
    Guid? TenantId { get; }
    Guid? ServiceId { get; }
    Portal? Portal { get; }
    IReadOnlySet<string> Permissions { get; }

    bool HasPermission(string permission);

    void Populate(
        Guid? userId,
        Guid? tenantId,
        IEnumerable<string> permissions,
        Portal? portal = null,
        Guid? serviceId = null);
}
