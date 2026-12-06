using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : GenericRepository<User>, IUserRepository
{
    public UserRepository(BaseInjector<User> baseInjector) : base(baseInjector)
    {
    }

    public async Task<User?> FindForLoginAsync(string email, Portal portal, CancellationToken cancellationToken = default)
    {
        return await UserSpecification.ForLogin(email, portal)
            .BuildQuery(_context.Users)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetPermissionNamesAsync(Guid? roleId, Guid? tenantId, CancellationToken cancellationToken = default)
    {
        if (roleId == null)
            return [];

        return await RolePermissionSpecification.ForRole(roleId.Value, tenantId)
            .BuildQuery(_context.RolePermissions)
            .Select(permission => permission.PermissionName)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task RecordLoginAsync(User user, string token, int expiryInDays, LoginContext context, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        user.LastLogin = now;
        // Always written, even if the loaded value was already 0, so a wrong password counted at the same moment is cleared too.
        user.FailedLoginCount = 0;
        _context.Entry(user).Property(entity => entity.FailedLoginCount).IsModified = true;
        _context.UserLoginTokens.Add(new UserLoginToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId ?? Guid.Empty,
            ServiceId = user.ServiceId,
            LoginAccessToken = token,
            Interface = InterfaceType.Web,
            ExpiryInDays = expiryInDays,
            CreatedAt = now,
            ExpiresAt = now.AddDays(expiryInDays)
        });
        _context.UserLoginHistories.Add(History(user, context, now, failed: false));
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordFailedLoginAsync(User user, LoginContext context, CancellationToken cancellationToken = default)
    {
        _context.UserLoginHistories.Add(History(user, context, DateTime.UtcNow, failed: true));
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RecordWrongPasswordAsync(User user, LoginContext context, int maxFailedAttempts, CancellationToken cancellationToken = default)
    {
        await RecordFailedLoginAsync(user, context, cancellationToken);

        // One UPDATE: every SET reads the row as it was before the update, and PostgreSQL serialises concurrent
        // updates of the row, so parallel wrong passwords are all counted and exactly one of them locks the account.
        var now = DateTime.UtcNow;
        await _context.Users
            .IgnoreQueryFilters()
            .Where(entity => entity.Id == user.Id && entity.AuthStatus == AuthStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(entity => entity.FailedLoginCount, entity => entity.FailedLoginCount + 1)
                .SetProperty(entity => entity.AuthStatus,
                    entity => entity.FailedLoginCount + 1 >= maxFailedAttempts ? AuthStatus.Locked : AuthStatus.Active)
                .SetProperty(entity => entity.LockedAt,
                    entity => entity.FailedLoginCount + 1 >= maxFailedAttempts ? now : (DateTime?)null)
                .SetProperty(entity => entity.LockReason,
                    entity => entity.FailedLoginCount + 1 >= maxFailedAttempts ? LockReason.TooManyAttempts : (LockReason?)null),
                cancellationToken);

        return await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(entity => entity.Id == user.Id && entity.AuthStatus == AuthStatus.Locked, cancellationToken);
    }

    public async Task DeleteLoginTokenAsync(Guid userId, string token, CancellationToken cancellationToken = default)
    {
        var session = await UserLoginTokenSpecification.ByToken(token, userId)
            .BuildQuery(_context.UserLoginTokens)
            .FirstOrDefaultAsync(cancellationToken);
        if (session == null)
            return;

        _context.UserLoginTokens.Remove(session);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<LoginSession?> FindActiveSessionAsync(string token, CancellationToken cancellationToken = default)
    {
        var session = await UserLoginTokenSpecification.ByToken(token)
            .BuildQuery(_context.UserLoginTokens)
            .FirstOrDefaultAsync(cancellationToken);
        if (session == null)
            return null;

        if (session.ExpiresAt <= DateTime.UtcNow)
        {
            _context.UserLoginTokens.Remove(session);
            await _context.SaveChangesAsync(cancellationToken);
            return null;
        }

        var user = await new UserSpecification
            {
                Id = session.UserId,
                IgnoreQueryFilters = true,
                AsNoTracking = true
            }
            .BuildQuery(_context.Users)
            .FirstOrDefaultAsync(cancellationToken);
        if (user == null || user.AuthStatus != AuthStatus.Active)
            return null;

        var permissions = await GetPermissionNamesAsync(user.RoleId, user.TenantId, cancellationToken);
        return new LoginSession
        {
            UserId = user.Id,
            TenantId = user.TenantId,
            ServiceId = user.ServiceId,
            Portal = user.Portal,
            AuthStatus = user.AuthStatus,
            Permissions = permissions
        };
    }

    public async Task<RoleOptionDto?> FindRoleAsync(Guid roleId, Portal portal, CancellationToken cancellationToken = default)
    {
        return await new RoleSpecification { Id = roleId, Portal = portal, IgnoreQueryFilters = true }
            .BuildQuery(_context.Roles)
            .Select(RoleOption)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default)
    {
        _context.Users.Add(user);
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
            ConstraintName: AppDbContext.UserEmailIndex
        })
        {
            // Nothing was saved; forget the pending changes (including queued emails) so a later save cannot send them.
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<ActionTokenInfo?> FindActionTokenAsync(string tokenHash, UserActionTokenPurpose purpose, CancellationToken cancellationToken = default)
    {
        return await _context.UserActionTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(token => token.TokenHash == tokenHash && token.Purpose == purpose)
            .Select(token => new ActionTokenInfo
            {
                TokenId = token.Id,
                UserId = token.UserId,
                ExpiresAt = token.ExpiresAt,
                UsedAt = token.UsedAt,
                RevokedAt = token.RevokedAt,
                Portal = token.User!.Portal,
                UserStatus = token.User.AuthStatus,
                FirstName = token.User.FirstName,
                Email = token.User.Email
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> LockByAdminAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var locked = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.AuthStatus == AuthStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.AuthStatus, AuthStatus.Locked)
                .SetProperty(user => user.LockReason, LockReason.LockedByAdmin)
                .SetProperty(user => user.LockedAt, now),
                cancellationToken);
        if (locked != 1)
            return false;

        await _context.UserLoginTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ChangeRoleAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Holds the role so it can't be deleted until this admin has it.
        var roleExists = await _context.Roles
            .FromSqlInterpolated($"SELECT * FROM \"Roles\" WHERE \"Id\" = {roleId} FOR SHARE")
            .IgnoreQueryFilters()
            .AnyAsync(cancellationToken);
        if (!roleExists)
            return false;

        await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.AuthStatus != AuthStatus.Deleted)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.RoleId, roleId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SoftDeleteAsync(Guid userId, Guid deletedBy, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var deleted = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && (user.AuthStatus == AuthStatus.Active || user.AuthStatus == AuthStatus.Locked))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.AuthStatus, AuthStatus.Deleted)
                .SetProperty(user => user.DeletedAt, now)
                .SetProperty(user => user.DeletedBy, deletedBy)
                .SetProperty(user => user.LockReason, (LockReason?)null)
                .SetProperty(user => user.LockedAt, (DateTime?)null),
                cancellationToken);
        if (deleted != 1)
            return false;

        await _context.UserLoginTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId && token.UsedAt == null && token.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, now), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UnlockAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var unlocked = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.AuthStatus == AuthStatus.Locked)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.AuthStatus, AuthStatus.Active)
                .SetProperty(user => user.LockReason, (LockReason?)null)
                .SetProperty(user => user.LockedAt, (DateTime?)null)
                .SetProperty(user => user.FailedLoginCount, 0),
                cancellationToken);
        return unlocked == 1;
    }

    public async Task ReplaceActionTokenAsync(UserActionToken newToken, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == newToken.UserId
                && token.Purpose == newToken.Purpose
                && token.UsedAt == null
                && token.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, newToken.CreatedAt), cancellationToken);
        _context.UserActionTokens.Add(newToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> ResetPasswordAsync(Guid tokenId, Guid userId, string passwordHash, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var used = await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.Id == tokenId
                && token.Purpose == UserActionTokenPurpose.PasswordReset
                && token.UsedAt == null
                && token.RevokedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);
        if (used != 1)
            return false;

        // Status is not touched: a reset never unlocks a Locked account.
        var updated = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && (user.AuthStatus == AuthStatus.Active || user.AuthStatus == AuthStatus.Locked))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.PasswordHash, passwordHash)
                .SetProperty(user => user.FailedLoginCount, 0),
                cancellationToken);
        if (updated != 1)
            return false;

        await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId
                && token.Purpose == UserActionTokenPurpose.PasswordReset
                && token.UsedAt == null
                && token.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, now), cancellationToken);
        await _context.UserLoginTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, string passwordHash, string keepSessionToken, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var updated = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.AuthStatus == AuthStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.PasswordHash, passwordHash)
                .SetProperty(user => user.FailedLoginCount, 0),
                cancellationToken);
        if (updated != 1)
            return false;

        await _context.UserLoginTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId && token.LoginAccessToken != keepSessionToken)
            .ExecuteDeleteAsync(cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteInvitedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // Tokens and login history go with the user (cascading foreign keys).
        var deleted = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.Portal == Portal.System && user.AuthStatus == AuthStatus.Invited)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted == 1;
    }

    public async Task<bool> AcceptInvitationAsync(Guid tokenId, Guid userId, string passwordHash, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // Each UPDATE re-checks the state and PostgreSQL serialises row updates, so only one parallel accept wins.
        var used = await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.Id == tokenId
                && token.Purpose == UserActionTokenPurpose.Invitation
                && token.UsedAt == null
                && token.RevokedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);
        if (used != 1)
            return false;

        var activated = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId && user.AuthStatus == AuthStatus.Invited)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.PasswordHash, passwordHash)
                .SetProperty(user => user.AuthStatus, AuthStatus.Active)
                .SetProperty(user => user.EmailConfirmed, true)
                .SetProperty(user => user.FailedLoginCount, 0),
                cancellationToken);
        if (activated != 1)
            return false;

        await _context.UserActionTokens
            .IgnoreQueryFilters()
            .Where(token => token.UserId == userId
                && token.Id != tokenId
                && token.Purpose == UserActionTokenPurpose.Invitation
                && token.UsedAt == null
                && token.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, now), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static readonly System.Linq.Expressions.Expression<Func<Role, RoleOptionDto>> RoleOption = role => new RoleOptionDto
    {
        Id = role.Id,
        Name = role.Name,
        Description = role.Description,
        IsSuper = role.IsSuper
    };

    private static UserLoginHistory History(User user, LoginContext context, DateTime loginTime, bool failed) => new()
    {
        Id = Guid.NewGuid(),
        UserId = user.Id,
        TenantId = user.TenantId ?? Guid.Empty,
        ServiceId = user.ServiceId,
        LoginTime = loginTime,
        IsFailedLogin = failed,
        IPAddress = context.IpAddress ?? string.Empty,
        UserAgent = context.UserAgent ?? string.Empty
    };
}
