using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class RolePermission : IEntity
{
    public Guid Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public Guid RoleId { get; set; }
    public Role? Role { get; set; }
    public string PermissionName { get; set; } = string.Empty;
    public Permission? Permission { get; set; }
}
