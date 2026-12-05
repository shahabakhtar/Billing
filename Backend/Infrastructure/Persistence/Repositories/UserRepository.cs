using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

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
