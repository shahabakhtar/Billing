namespace Billing.Application.DTO;

public sealed class RoleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSuper { get; set; }

    // Deleted admins are not counted.
    public int UserCount { get; set; }
    public int PermissionCount { get; set; }
}

public sealed class RoleDetailsDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSuper { get; set; }
    public int UserCount { get; set; }
    public List<string> Permissions { get; set; } = [];
}

public sealed class SaveRoleRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<string>? Permissions { get; set; }
}

// One page (e.g. Users) of the permission picker.
public sealed class PermissionGroupDto
{
    public string GroupName { get; set; } = string.Empty;
    public List<PermissionDto> Permissions { get; set; } = [];
}

public sealed class PermissionDto
{
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ParentName { get; set; }
}
