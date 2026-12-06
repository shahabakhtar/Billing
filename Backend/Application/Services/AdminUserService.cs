using System.Linq.Expressions;
using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Microsoft.Extensions.Options;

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
        // The latest open invitation; it may already have expired, which the portal shows as "invite expired".
        InviteExpiresAt = user.AuthStatus == AuthStatus.Invited
            ? user.ActionTokens
                .Where(token => token.Purpose == UserActionTokenPurpose.Invitation && token.UsedAt == null && token.RevokedAt == null)
                .Max(token => (DateTime?)token.ExpiresAt)
            : null,
        RoleId = user.RoleId,
        RoleName = user.Role != null ? user.Role.Name : null,
        IsSuper = user.IsSuper,
        LastLogin = user.LastLogin
    };

    private readonly IUserRepository _users;
    private readonly IEmailService _emails;
    private readonly ICurrentUser _currentUser;
    private readonly AdminPortalConfig _portal;

    public AdminUserService(IUserRepository users, IEmailService emails, ICurrentUser currentUser, IOptions<AdminPortalConfig> portal)
    {
        _users = users;
        _emails = emails;
        _currentUser = currentUser;
        _portal = portal.Value;
    }

    /// <summary>The roles an admin user can be given.</summary>
    public Task<IReadOnlyList<RoleOptionDto>> GetRoles(CancellationToken cancellationToken = default)
        => _users.GetRolesAsync(Portal.System, cancellationToken);

    /// <summary>
    /// Whether an email already belongs to any user, in any portal or status (deleted included), ignoring case and
    /// surrounding spaces. For checking an email field while the admin types; Create checks again on save.
    /// Blank means not taken.
    /// </summary>
    public async Task<EmailTakenDto> EmailTaken(string? email)
    {
        var normalized = email?.Trim() ?? string.Empty;
        return new EmailTakenDto { Taken = normalized.Length > 0 && await EmailInUse(normalized) };
    }

    /// <summary>
    /// Invites a new admin: creates the user as Invited with the chosen System-portal role, and emails a single-use
    /// link to set a password that works for <see cref="ActionToken.InvitationLifetime"/>. The user, the invitation
    /// token and the email are saved together, so there is never an invited user without an invitation or the reverse.
    /// The email must not belong to any other user, in any portal or status (deleted users included), ignoring case.
    /// Only a super admin can give a super role.
    /// </summary>
    public async Task<AdminUserDto> Create(CreateAdminUserRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var inviterId = _currentUser.UserId ?? throw new UnauthorizedException();

        var role = await _users.FindRoleAsync(request.RoleId, Portal.System, cancellationToken)
            ?? throw new UserVisibleException("Choose one of the listed roles.", key: nameof(request.RoleId));

        var inviter = await _users.GetBySpec(new UserSpecification { Id = inviterId, IgnoreQueryFilters = true }, user => new
        {
            user.FirstName,
            user.LastName,
            user.Email,
            IsSuper = user.IsSuper || (user.Role != null && user.Role.IsSuper)
        }) ?? throw new UnauthorizedException();

        if (role.IsSuper && !inviter.IsSuper)
            throw new UserVisibleException($"Only a super admin can give the {role.Name} role. Choose another role.", key: nameof(request.RoleId));

        if (await EmailInUse(email))
            throw EmailTaken();

        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Email = email,
            UserName = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName?.Trim() ?? string.Empty,
            Title = request.Title?.Trim() ?? string.Empty,
            PhoneNumber = request.PhoneNumber?.Trim() ?? string.Empty,
            TimeZone = string.IsNullOrWhiteSpace(request.TimeZone) ? "UTC" : request.TimeZone.Trim(),
            RoleId = role.Id,
            AuthStatus = AuthStatus.Invited
        };
        var token = ActionToken.Issue(user, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, inviterId);

        var inviterName = string.Join(" ", new[] { inviter.FirstName, inviter.LastName }.Where(name => !string.IsNullOrWhiteSpace(name)));
        await _emails.QueueAsync(user.Email, user.FullName, new AdminInvitationEmail(
            FirstName: user.FirstName,
            InviterName: string.IsNullOrEmpty(inviterName) ? inviter.Email : inviterName,
            RoleName: role.Name,
            Note: string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            AcceptLink: _portal.AcceptInvitationLink(token),
            ExpiresInDays: (int)ActionToken.InvitationLifetime.TotalDays));

        // Saves the user and the queued email in one transaction; the unique index catches a parallel invite of the same email.
        if (!await _users.TryAddAsync(user, cancellationToken))
            throw EmailTaken();

        return await Get(user.Id);
    }

    private Task<bool> EmailInUse(string email) => _users.AnyBySpec(new UserSpecification
    {
        Email = email,
        MatchEmailExactly = true,
        IgnoreQueryFilters = true
    });

    private static UserVisibleException EmailTaken()
        => new("This email already belongs to an account, including deleted ones. Use a different email.", key: nameof(CreateAdminUserRequest.Email));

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
