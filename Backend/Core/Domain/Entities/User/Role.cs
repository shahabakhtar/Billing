using System.ComponentModel.DataAnnotations;
using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class Role : IEntity
{
    [Key]
    public Guid Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public Portal Portal { get; set; } = Portal.System;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DefaultLoginPage { get; set; } = string.Empty;
    public bool HaveCustomPermissions { get; set; }
    public bool IsSuper { get; set; }
    public List<RolePermission> RolePermissions { get; set; } = [];
}

public static class Roles
{
    public static readonly Guid SystemOwnerId = Guid.Parse("b8c4e1a2-5d67-4f80-9a12-3e6c7d8f9012");
    public static readonly Guid ServiceOwnerId = Guid.Parse("97bd8d33-c466-4b6f-aaab-761eceeede01");

    public static Role SystemOwner => Create(SystemOwnerId, Portal.System, "/admin");

    public static Role ServiceOwner => Create(ServiceOwnerId, Portal.ServicePortal, "/dashboard");

    private static Role Create(Guid id, Portal portal, string loginPage) => new()
    {
        Id = id,
        Portal = portal,
        Name = "Owner",
        Code = "owner",
        DefaultLoginPage = loginPage,
        IsSuper = true,
        RolePermissions = Permissions.PermissionSet().Select(permission => new RolePermission
        {
            RoleId = id,
            PermissionName = permission.Name
        }).ToList()
    };
}
