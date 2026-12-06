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

        var inviter = await CurrentAdmin(inviterId);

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
        user.Color = AvatarColors.For(user.Id);
        var token = ActionToken.Issue(user, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, inviterId);

        await QueueInvitationEmail(user.Email, user.FirstName, user.FullName, inviter.Name, role.Name, request.Note, token);

        // Saves the user and the queued email in one transaction; the unique index catches a parallel invite of the same email.
        if (!await _users.TryAddAsync(user, cancellationToken))
            throw EmailTaken();

        return await Get(user.Id);
    }

    /// <summary>
    /// Edits an admin's profile, also while Locked. The email can change only once the admin has joined; it changes at
    /// once and the old address is told. Only a super admin can edit a super admin.
    /// </summary>
    public async Task<AdminUserDto> Update(Guid id, UpdateAdminUserRequest request, CancellationToken cancellationToken = default)
    {
        var editorId = _currentUser.UserId ?? throw new UnauthorizedException();
        var specification = AdminUsers();
        specification.Id = id;
        specification.AsNoTracking = false;
        var user = await _users.GetBySpec(specification) ?? throw new NotFoundException("Admin user", id);

        var editor = await CurrentAdmin(editorId);
        if ((user.IsSuper || user.Role?.IsSuper == true) && !editor.IsSuper)
            throw new ForbiddenException("Only a super admin can edit a super admin.");

        var email = request.Email.Trim().ToLowerInvariant();
        var oldEmail = user.Email;
        var emailChanged = !string.Equals(email, oldEmail, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            if (user.AuthStatus == AuthStatus.Invited)
                throw new UserVisibleException(
                    $"You can change the email once {user.FullName} has joined. To fix a typo, cancel the invitation and invite again.",
                    key: nameof(request.Email));
            if (await EmailInUse(email))
                throw EmailTaken();
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName?.Trim() ?? string.Empty;
        user.Title = request.Title?.Trim() ?? string.Empty;
        user.PhoneNumber = request.PhoneNumber?.Trim() ?? string.Empty;
        user.TimeZone = string.IsNullOrWhiteSpace(request.TimeZone) ? "UTC" : request.TimeZone.Trim();
        user.Color = AvatarColors.All.First(color => string.Equals(color, request.Color, StringComparison.OrdinalIgnoreCase));
        if (emailChanged)
        {
            user.Email = email;
            user.UserName = email;
            await _emails.QueueAsync(oldEmail, user.FullName, new AdminEmailChangedEmail(user.FirstName, editor.Name, email));
        }

        if (!await _users.TrySaveAsync(cancellationToken))
            throw EmailTaken();

        return await Get(id);
    }

    // Applies on the admin's next request; nobody is signed out. The editor is a super admin whenever a super role is
    // given or taken away, so at least one super admin always remains.
    public async Task<AdminUserDto> ChangeRole(Guid id, ChangeAdminRoleRequest request, CancellationToken cancellationToken = default)
    {
        var editorId = _currentUser.UserId ?? throw new UnauthorizedException();
        if (id == editorId)
            throw new UserVisibleException("You can't change your own role. Ask another admin to change it.", key: nameof(request.RoleId));

        var specification = AdminUsers();
        specification.Id = id;
        var admin = await _users.GetBySpec(specification, user => new
        {
            user.RoleId,
            IsSuper = user.IsSuper || (user.Role != null && user.Role.IsSuper)
        }) ?? throw new NotFoundException("Admin user", id);

        var editor = await CurrentAdmin(editorId);
        if (admin.IsSuper && !editor.IsSuper)
            throw new ForbiddenException("Only a super admin can change a super admin's role.");

        var role = await _users.FindRoleAsync(request.RoleId, Portal.System, cancellationToken)
            ?? throw new UserVisibleException("Choose one of the listed roles.", key: nameof(request.RoleId));
        if (admin.RoleId == role.Id)
            return await Get(id);
        if (role.IsSuper && !editor.IsSuper)
            throw new UserVisibleException($"Only a super admin can give the {role.Name} role. Choose another role.", key: nameof(request.RoleId));

        if (!await _users.ChangeRoleAsync(id, role.Id, cancellationToken))
            throw new UserVisibleException("That role was just deleted. Choose another role.", key: nameof(request.RoleId));

        return await Get(id);
    }

    /// <summary>Locks an active admin at once: their sessions end and sign-in shows the Locked screen.</summary>
    public async Task<AdminUserDto> Lock(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == (_currentUser.UserId ?? throw new UnauthorizedException()))
            throw new UserVisibleException("You can't lock yourself.");

        var admin = await LockState(id);
        if (admin.IsSuper)
            throw new UserVisibleException($"{admin.Name} is a super admin and can't be locked.");
        if (admin.Status == AuthStatus.Invited)
            throw new UserVisibleException($"{admin.Name} hasn't joined yet. Cancel the invitation instead.");
        if (admin.Status == AuthStatus.Locked)
            throw new UserVisibleException($"{admin.Name} is already locked.");

        if (!await _users.LockByAdminAsync(id, cancellationToken))
            throw new UserVisibleException($"{admin.Name} changed while you were locking them. Refresh and try again.");
        return await Get(id);
    }

    /// <summary>Unlocks an admin, whoever locked them; their failed sign-in count starts again from zero.</summary>
    public async Task<AdminUserDto> Unlock(Guid id, CancellationToken cancellationToken = default)
    {
        var admin = await LockState(id);
        if (admin.Status != AuthStatus.Locked)
            throw new UserVisibleException($"{admin.Name} isn't locked.");

        if (!await _users.UnlockAsync(id, cancellationToken))
            throw new UserVisibleException($"{admin.Name} changed while you were unlocking them. Refresh and try again.");
        return await Get(id);
    }

    /// <summary>Soft-deletes an admin who has joined, locked or not. The email stays taken; Owners can't be deleted.</summary>
    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var deleterId = _currentUser.UserId ?? throw new UnauthorizedException();
        if (id == deleterId)
            throw new UserVisibleException("You can't delete yourself.");

        var admin = await LockState(id);
        if (admin.IsSuper)
            throw new UserVisibleException($"{admin.Name} is a super admin and can't be deleted.");
        if (admin.Status == AuthStatus.Invited)
            throw new UserVisibleException($"{admin.Name} hasn't joined yet. Cancel the invitation instead.");

        if (!await _users.SoftDeleteAsync(id, deleterId, cancellationToken))
            throw new UserVisibleException($"{admin.Name} changed while you were deleting them. Refresh and try again.");
    }

    private async Task<(string Name, AuthStatus Status, bool IsSuper)> LockState(Guid id)
    {
        var specification = AdminUsers();
        specification.Id = id;
        var admin = await _users.GetBySpec(specification, user => new
        {
            user.FirstName,
            user.LastName,
            user.AuthStatus,
            IsSuper = user.IsSuper || (user.Role != null && user.Role.IsSuper)
        }) ?? throw new NotFoundException("Admin user", id);

        var name = string.Join(" ", new[] { admin.FirstName, admin.LastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return (name, admin.AuthStatus, admin.IsSuper);
    }

    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);

    /// <summary>Sends a new link that works for another 7 days; earlier links stop working.</summary>
    public async Task<AdminUserDto> ResendInvitation(Guid id, CancellationToken cancellationToken = default)
    {
        var senderId = _currentUser.UserId ?? throw new UnauthorizedException();
        var specification = AdminUsers();
        specification.Id = id;
        var invitee = await _users.GetBySpec(specification, user => new
        {
            user.Email,
            user.FirstName,
            user.LastName,
            user.AuthStatus,
            RoleName = user.Role != null ? user.Role.Name : string.Empty,
            LastSentAt = user.ActionTokens
                .Where(token => token.Purpose == UserActionTokenPurpose.Invitation)
                .Max(token => (DateTime?)token.CreatedAt)
        }) ?? throw new NotFoundException("Admin user", id);

        var fullName = string.Join(" ", new[] { invitee.FirstName, invitee.LastName }.Where(name => !string.IsNullOrWhiteSpace(name)));
        if (invitee.AuthStatus != AuthStatus.Invited)
            throw new UserVisibleException($"{fullName} has already joined, so there is no invitation to resend.");
        if (invitee.LastSentAt > DateTime.UtcNow - ResendCooldown)
            throw new UserVisibleException("Wait a minute before sending another invitation.");

        var sender = await CurrentAdmin(senderId);
        var (invitation, token) = ActionToken.New(id, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, senderId);
        await QueueInvitationEmail(invitee.Email, invitee.FirstName, fullName, sender.Name, invitee.RoleName, note: null, token);
        await _users.ReplaceActionTokenAsync(invitation, cancellationToken);

        return await Get(id);
    }

    /// <summary>Withdraws an invitation by deleting the admin who never joined, so the email can be used again.</summary>
    public async Task CancelInvitation(Guid id, CancellationToken cancellationToken = default)
    {
        if (await _users.DeleteInvitedAsync(id, cancellationToken))
            return;

        var admin = await Get(id);
        throw new UserVisibleException($"{admin.FullName} has already joined, so the invitation can't be cancelled.");
    }

    private async Task<(string Name, bool IsSuper)> CurrentAdmin(Guid id)
    {
        var admin = await _users.GetBySpec(new UserSpecification { Id = id, IgnoreQueryFilters = true }, user => new
        {
            user.FirstName,
            user.LastName,
            user.Email,
            IsSuper = user.IsSuper || (user.Role != null && user.Role.IsSuper)
        }) ?? throw new UnauthorizedException();

        var name = string.Join(" ", new[] { admin.FirstName, admin.LastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return (string.IsNullOrEmpty(name) ? admin.Email : name, admin.IsSuper);
    }

    private Task QueueInvitationEmail(string email, string firstName, string fullName, string inviterName, string roleName, string? note, string token)
        => _emails.QueueAsync(email, fullName, new AdminInvitationEmail(
            FirstName: firstName,
            InviterName: inviterName,
            RoleName: roleName,
            Note: string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            AcceptLink: _portal.AcceptInvitationLink(token),
            ExpiresInDays: (int)ActionToken.InvitationLifetime.TotalDays));

    private Task<bool> EmailInUse(string email) => _users.AnyBySpec(new UserSpecification
    {
        Email = email,
        MatchEmailExactly = true,
        IgnoreQueryFilters = true
    });

    private static UserVisibleException EmailTaken()
        => new("This email already belongs to an account, including deleted ones. Use a different email.", key: nameof(CreateAdminUserRequest.Email));

    /// <summary>
    /// Pages through admin users. Supports <c>searchTerm</c> (name, email, phone), <c>filters.status</c>,
    /// <c>filters.roleId</c> and <c>sortBy</c> / <c>sortMode</c>. Other filters and search columns from the client are ignored,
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
            // An unreadable role id matches nobody rather than everybody.
            if (filters.Remove("roleId", out var roleId))
                specification.RoleId = FilterValueUtil.TryParseGuid(roleId, out var parsed) ? parsed : Guid.Empty;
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
