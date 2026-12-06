using System.Linq.Expressions;
using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

/// <summary>Reads the admin users of the billing system (<see cref="Portal.System"/>).</summary>
public sealed class AdminUserService
{
    public const int MaxPageSize = 100;

    // Only these columns can be sorted on. Anything else falls back to the specification's name order.
    private static readonly Dictionary<string, string> SortableColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["firstName"] = nameof(User.FirstName),
        ["lastName"] = nameof(User.LastName),
        ["email"] = nameof(User.Email),
        ["status"] = nameof(User.AuthStatus),
        ["lastLogin"] = nameof(User.LastLogin)
    };

    private static readonly Expression<Func<User, AdminUserDto>> ToDto = user => new AdminUserDto
    {
        Id = user.Id,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Title = user.Title,
        Color = user.Color,
        Avatar = user.Avatar,
        TimeZone = user.TimeZone,
        Status = user.AuthStatus,
        LockReason = user.LockReason,
        LockedAt = user.LockedAt,
        RoleId = user.RoleId,
        RoleName = user.Role != null ? user.Role.Name : null,
        IsSuper = user.IsSuper,
        LastLogin = user.LastLogin
    };

    private readonly IUserRepository _users;

    public AdminUserService(IUserRepository users)
    {
        _users = users;
    }

    /// <summary>
    /// Pages through admin users. Supports <c>searchTerm</c> (name, email, phone), <c>filters.status</c>
    /// and <c>sortBy</c> / <c>sortMode</c>. Other filters and search columns from the client are ignored,
    /// so a caller can never query columns such as the password hash.
    /// <c>filters.status</c> takes one status or several (<c>["Invited", "Locked"]</c>, or comma-separated) and
    /// matches admins in any of them; unknown values are dropped, and none left means no status filter.
    /// Deleted admins never appear, even when asked for.
    /// </summary>
    public Task<PaginatedResponse<AdminUserDto>> GetList(PaginationRequest? request)
    {
        request ??= new PaginationRequest();

        var specification = AdminUsers();
        specification.SearchTerm = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm;
        if (request.Filters != null)
        {
            var filters = new Dictionary<string, object>(request.Filters, StringComparer.OrdinalIgnoreCase);
            if (filters.Remove("status", out var status))
            {
                var statuses = FilterValueUtil.ParseEnumList<AuthStatus>(status)
                    .Where(value => Enum.IsDefined(value))
                    .Distinct()
                    .ToList();
                if (statuses.Count > 0)
                    specification.AuthStatuses = statuses;
            }
        }

        var page = new PaginationRequest
        {
            PageNumber = Math.Max(1, request.PageNumber),
            PageSize = Math.Clamp(request.PageSize, 1, MaxPageSize),
            SortBy = SortableColumns.GetValueOrDefault(request.SortBy?.Trim() ?? string.Empty, string.Empty),
            SortMode = string.Equals(request.SortMode, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc"
        };

        return _users.GetPaginatedListBySpec(specification, page, ToDto);
    }

    public async Task<AdminUserDto> Get(Guid id)
    {
        var specification = AdminUsers();
        specification.Id = id;

        return await _users.GetBySpec(specification, ToDto)
            ?? throw new NotFoundException("Admin user", id);
    }

    private static UserSpecification AdminUsers() => new()
    {
        Portal = Portal.System,
        ExcludeDeleted = true
    };
}
