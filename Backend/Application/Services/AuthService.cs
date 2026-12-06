using System.Security.Claims;
using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

public sealed class AuthService
{
    private const string MismatchMessage = "Email or password didn't match.";
    private const string BlockedMessage = "You do not have permission to login, please contact admin.";

    private readonly IUserRepository _users;
    private readonly IAccessTokenFactory _tokens;

    public AuthService(IUserRepository users, IAccessTokenFactory tokens)
    {
        _users = users;
        _tokens = tokens;
    }

    public Task<AuthResponse> Login(AuthRequest request, LoginContext context, CancellationToken cancellationToken = default)
        => SignIn(request, Portal.ServicePortal, context, cancellationToken);

    public Task<AuthResponse> SystemLogin(AuthRequest request, LoginContext context, CancellationToken cancellationToken = default)
        => SignIn(request, Portal.System, context, cancellationToken);

    public Task<AuthResponse> ClientLogin(AuthRequest request, LoginContext context, CancellationToken cancellationToken = default)
        => SignIn(request, Portal.ServiceClient, context, cancellationToken);

    public async Task Logout(string? bearerToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(bearerToken) || !_tokens.TryReadUserId(bearerToken, out var userId))
            throw new UnauthorizedException("Token not found");

        await _users.DeleteLoginTokenAsync(userId, bearerToken, cancellationToken);
    }

    private async Task<AuthResponse> SignIn(AuthRequest request, Portal portal, LoginContext context, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            throw new ModelValidationException("Email and password are required.");

        var user = await _users.FindForLoginAsync(request.Email, portal, cancellationToken);
        if (user == null || !AccountMatchesPortal(user, portal))
            throw new AuthException(MismatchMessage);

        // Checked before the password, so every try on a locked account (right or wrong) gets the Account locked screen.
        if (user.AuthStatus == AuthStatus.Locked)
        {
            await _users.RecordFailedLoginAsync(user, context, cancellationToken);
            throw new AccountLockedException(user.LockReason ?? LockReason.LockedByAdmin);
        }

        if (!PasswordHasher.Verify(user.PasswordHash, request.Password))
        {
            if (!LoginLockout.CanLock(user))
            {
                await _users.RecordFailedLoginAsync(user, context, cancellationToken);
                throw new AuthException(MismatchMessage);
            }

            var locked = await _users.RecordWrongPasswordAsync(user, context, LoginLockout.MaxFailedAttempts, cancellationToken);
            if (locked)
                throw new AccountLockedException(LockReason.TooManyAttempts);
            throw new AuthException(MismatchMessage);
        }

        if (user.AuthStatus != AuthStatus.Active)
        {
            await _users.RecordFailedLoginAsync(user, context, cancellationToken);
            throw new AuthException(BlockedMessage);
        }

        var permissions = await _users.GetPermissionNamesAsync(user.RoleId, user.TenantId, cancellationToken);
        var expiryInDays = request.RememberMe ? 30 : 1;
        var expires = DateTime.UtcNow.AddDays(expiryInDays);
        var claims = new List<Claim>
        {
            // Without it, two sign-ins in the same second get identical tokens, so their sessions can't be told apart.
            new("jti", Guid.NewGuid().ToString()),
            new("sub", user.Id.ToString()),
            new("email", user.Email),
            new("name", user.FullName),
            new("role", user.RoleId?.ToString() ?? string.Empty),
            new(CustomClaimTypes.TenantId, user.TenantId?.ToString() ?? string.Empty),
            new(CustomClaimTypes.ServiceId, user.ServiceId?.ToString() ?? string.Empty),
            new(CustomClaimTypes.Portal, user.Portal.ToString())
        };
        var token = _tokens.Create(claims, expires);
        await _users.RecordLoginAsync(user, token, expiryInDays, context, cancellationToken);

        return new AuthResponse
        {
            Token = token,
            User = new UserAuthResponse
            {
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                FullName = user.FullName,
                Email = user.Email,
                RoleId = user.RoleId,
                RoleName = user.Role?.Name,
                DefaultLoginPage = string.IsNullOrWhiteSpace(user.Role?.DefaultLoginPage)
                    ? DefaultPage(user.Portal)
                    : user.Role!.DefaultLoginPage,
                Color = user.Color,
                Permissions = permissions.ToList(),
                TenantId = user.TenantId,
                ServiceId = user.ServiceId,
                Portal = user.Portal
            }
        };
    }

    private static bool AccountMatchesPortal(User user, Portal portal)
    {
        if (user.Portal != portal)
            return false;

        if (portal == Portal.System)
            return user.TenantId == null && user.ServiceId == null;

        return user.TenantId != null && user.ServiceId != null;
    }

    private static string DefaultPage(Portal portal) => portal switch
    {
        Portal.System => "/admin",
        Portal.ServiceClient => "/account",
        _ => "/dashboard"
    };
}
