using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Abstractions;

public interface IRoleRepository : IGenericRepository<Role>
{
    Task<PaginatedResponse<RoleDto>> GetPageAsync(RoleSpecification specification, PaginationRequest page, CancellationToken cancellationToken = default);

    Task<RoleDetailsDto?> GetDetailsAsync(Guid id, Portal portal, CancellationToken cancellationToken = default);

    /// <summary>Users who have the role, not counting deleted ones.</summary>
    Task<int> CountUsersAsync(Guid roleId, CancellationToken cancellationToken = default);

    /// <summary>Saves a new role with its permissions; false, saving nothing, when its name clashes with another role's.</summary>
    Task<bool> TryAddAsync(Role role, CancellationToken cancellationToken = default);

    /// <summary>Saves pending changes; false, saving nothing, when a role name would clash with another role's.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the tracked role's permissions exactly <paramref name="permissionNames"/> (saved by the next save).</summary>
    void SetPermissions(Role role, IReadOnlyCollection<string> permissionNames);

    /// <summary>
    /// Deletes a role with its permissions. Deleted admins who had it lose the link. False, deleting nothing, when an
    /// admin who isn't deleted still has the role.
    /// </summary>
    Task<bool> DeleteUnusedAsync(Guid roleId, CancellationToken cancellationToken = default);
}
