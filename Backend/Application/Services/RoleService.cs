using System.Text.RegularExpressions;
using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

/// <summary>The roles of the admin portal (<see cref="Portal.System"/>) and their permissions.</summary>
public sealed partial class RoleService
{
    public const int MaxPageSize = 100;

    private static readonly Permission[] AdminPermissions = Permissions.PermissionSet()
        .Where(permission => permission.Portal == Portal.System)
        .ToArray();

    private readonly IRoleRepository _roles;
    private readonly IUserRepository _users;
    private readonly ICurrentUser _currentUser;

    public RoleService(IRoleRepository roles, IUserRepository users, ICurrentUser currentUser)
    {
        _roles = roles;
        _users = users;
        _currentUser = currentUser;
    }

    public Task<PaginatedResponse<RoleOptionDto>> Lookup(PaginationRequest? request)
        => _roles.GetPaginatedListBySpec(AdminRoles(request), Page(request), role => new RoleOptionDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsSuper = role.IsSuper
        });

    public Task<PaginatedResponse<RoleDto>> GetList(PaginationRequest? request, CancellationToken cancellationToken = default)
        => _roles.GetPageAsync(AdminRoles(request), Page(request), cancellationToken);

    public async Task<RoleDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _roles.GetDetailsAsync(id, Portal.System, cancellationToken) ?? throw new NotFoundException("Role", id);

    // In the order Permissions.PermissionSet lists them, grouped by page.
    public static List<PermissionGroupDto> GetPermissions()
        => AdminPermissions
            .GroupBy(permission => permission.GroupName)
            .Select(group => new PermissionGroupDto
            {
                GroupName = group.Key,
                Permissions = group.Select(permission => new PermissionDto
                {
                    Name = permission.Name,
                    ShortName = permission.ShortName,
                    DisplayName = permission.DisplayName,
                    Description = permission.Description,
                    ParentName = permission.ParentPermissionName
                }).ToList()
            })
            .ToList();

    public async Task<RoleDetailsDto> Create(SaveRoleRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        var permissions = CheckedPermissions(request.Permissions);

        var role = new Role
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Name = name,
            Code = CodeFor(name),
            Description = request.Description?.Trim() ?? string.Empty,
            DefaultLoginPage = "/admin"
        };
        _roles.SetPermissions(role, permissions);
        if (!await _roles.TryAddAsync(role, cancellationToken))
            throw NameTaken(name);

        return await Get(role.Id, cancellationToken);
    }

    public async Task<RoleDetailsDto> Update(Guid id, SaveRoleRequest request, CancellationToken cancellationToken = default)
    {
        var role = await _roles.GetBySpec(new RoleSpecification { Id = id, Portal = Portal.System, IgnoreQueryFilters = true, AsNoTracking = false })
            ?? throw new NotFoundException("Role", id);
        if (role.IsSuper)
            throw new UserVisibleException($"The {role.Name} role has every permission and can't be edited.");
        if (await CurrentRoleId() == id)
            throw new UserVisibleException("You can't edit your own role. Ask another admin to change it.");

        var name = request.Name.Trim();
        var permissions = CheckedPermissions(request.Permissions);

        role.Name = name;
        role.Description = request.Description?.Trim() ?? string.Empty;
        _roles.SetPermissions(role, permissions);
        if (!await _roles.TrySaveAsync(cancellationToken))
            throw NameTaken(name);

        return await Get(id, cancellationToken);
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await _roles.GetBySpec(new RoleSpecification { Id = id, Portal = Portal.System, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Role", id);
        if (role.IsSuper)
            throw new UserVisibleException($"The {role.Name} role can't be deleted.");
        if (await CurrentRoleId() == id)
            throw new UserVisibleException("You can't delete your own role.");

        if (!await _roles.DeleteUnusedAsync(id, cancellationToken))
            throw InUse(role.Name, await _roles.CountUsersAsync(id, cancellationToken));
    }

    private static UserVisibleException InUse(string name, int users) => new(users == 1
        ? $"1 admin still has the {name} role. Give them another role first."
        : $"{users} admins still have the {name} role. Give them another role first.");

    private static UserVisibleException NameTaken(string name)
        => new($"There's already a role named {name}. Choose another name.", key: nameof(SaveRoleRequest.Name));

    // Every name must be an admin permission, and every child needs its parent.
    private static List<string> CheckedPermissions(IEnumerable<string>? requested)
    {
        var names = (requested ?? []).Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()).Distinct().ToList();
        var byName = AdminPermissions.ToDictionary(permission => permission.Name);

        if (names.Any(name => !byName.ContainsKey(name)))
            throw new UserVisibleException("Choose permissions from the list.", key: nameof(SaveRoleRequest.Permissions));

        var orphan = names
            .Select(name => byName[name])
            .FirstOrDefault(permission => permission.ParentPermissionName != null && !names.Contains(permission.ParentPermissionName));
        if (orphan != null)
        {
            var parent = byName[orphan.ParentPermissionName!].DisplayName;
            throw new UserVisibleException($"{orphan.DisplayName} needs {parent}. Add {parent} too.", key: nameof(SaveRoleRequest.Permissions));
        }

        return names;
    }

    private async Task<Guid?> CurrentRoleId()
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        return await _users.GetBySpec(new UserSpecification { Id = userId, IgnoreQueryFilters = true }, user => user.RoleId);
    }

    private static RoleSpecification AdminRoles(PaginationRequest? request) => new()
    {
        Portal = Portal.System,
        IgnoreQueryFilters = true,
        SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm
    };

    // Sorted by name only (the specification's order); the caller's sort and filters are ignored.
    private static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };

    private static string CodeFor(string name)
    {
        var code = NonCodeCharacters().Replace(name.ToLowerInvariant(), "_").Trim('_');
        return code.Length > 50 ? code[..50] : code;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonCodeCharacters();
}
