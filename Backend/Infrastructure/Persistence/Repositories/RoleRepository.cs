using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class RoleRepository : GenericRepository<Role>, IRoleRepository
{
    public RoleRepository(BaseInjector<Role> baseInjector) : base(baseInjector)
    {
    }

    public Task<PaginatedResponse<RoleDto>> GetPageAsync(RoleSpecification specification, PaginationRequest page, CancellationToken cancellationToken = default)
    {
        var users = _context.Users.IgnoreQueryFilters();
        return GetPaginatedListBySpec(specification, page, role => new RoleDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsSuper = role.IsSuper,
            UserCount = users.Count(user => user.RoleId == role.Id && user.AuthStatus != AuthStatus.Deleted),
            PermissionCount = role.RolePermissions.Count
        });
    }

    public async Task<RoleDetailsDto?> GetDetailsAsync(Guid id, Portal portal, CancellationToken cancellationToken = default)
    {
        var users = _context.Users.IgnoreQueryFilters();
        return await _context.Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(role => role.Id == id && role.Portal == portal)
            .Select(role => new RoleDetailsDto
            {
                Id = role.Id,
                Name = role.Name,
                Description = role.Description,
                IsSuper = role.IsSuper,
                UserCount = users.Count(user => user.RoleId == role.Id && user.AuthStatus != AuthStatus.Deleted),
                Permissions = role.RolePermissions.Select(permission => permission.PermissionName).OrderBy(name => name).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountUsersAsync(Guid roleId, CancellationToken cancellationToken = default)
        => _context.Users
            .IgnoreQueryFilters()
            .CountAsync(user => user.RoleId == roleId && user.AuthStatus != AuthStatus.Deleted, cancellationToken);

    public Task<bool> TryAddAsync(Role role, CancellationToken cancellationToken = default)
    {
        _context.Roles.Add(role);
        return TrySaveAsync(cancellationToken);
    }

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.RoleNameIndex
        })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public void SetPermissions(Role role, IReadOnlyCollection<string> permissionNames)
    {
        var wanted = permissionNames.ToHashSet();
        foreach (var removed in role.RolePermissions.Where(permission => !wanted.Contains(permission.PermissionName)).ToList())
        {
            role.RolePermissions.Remove(removed);
            _context.RolePermissions.Remove(removed);
        }

        var existing = role.RolePermissions.Select(permission => permission.PermissionName).ToHashSet();
        foreach (var name in wanted.Where(name => !existing.Contains(name)))
        {
            // Added to the set directly: a new entity with its Id set, reached only through a tracked role, would be
            // saved as an UPDATE.
            var permission = new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = name };
            _context.RolePermissions.Add(permission);
            role.RolePermissions.Add(permission);
        }
    }

    public async Task<bool> DeleteUnusedAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Locks the role row so an admin can't be given the role while it is being deleted.
        var locked = await _context.Roles
            .FromSqlInterpolated($"SELECT * FROM \"Roles\" WHERE \"Id\" = {roleId} FOR UPDATE")
            .IgnoreQueryFilters()
            .AnyAsync(cancellationToken);
        if (!locked)
            return false;

        var users = _context.Users.IgnoreQueryFilters().Where(user => user.RoleId == roleId);
        if (await users.AnyAsync(user => user.AuthStatus != AuthStatus.Deleted, cancellationToken))
            return false;

        await users.ExecuteUpdateAsync(setters => setters.SetProperty(user => user.RoleId, (Guid?)null), cancellationToken);
        await _context.RolePermissions
            .IgnoreQueryFilters()
            .Where(permission => permission.RoleId == roleId)
            .ExecuteDeleteAsync(cancellationToken);
        await _context.Roles
            .IgnoreQueryFilters()
            .Where(role => role.Id == roleId)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
