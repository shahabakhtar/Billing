using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Microsoft.Extensions.Options;

namespace Billing.Application.Services;

public sealed class PasswordService
{
    public static readonly TimeSpan ForgotCooldown = TimeSpan.FromMinutes(1);

    private readonly IUserRepository _users;
    private readonly IEmailService _emails;
    private readonly IEmailOutbox _outbox;
    private readonly ICurrentUser _currentUser;
    private readonly AdminPortalConfig _portal;

    public PasswordService(IUserRepository users, IEmailService emails, IEmailOutbox outbox, ICurrentUser currentUser, IOptions<AdminPortalConfig> portal)
    {
        _users = users;
        _emails = emails;
        _outbox = outbox;
        _currentUser = currentUser;
        _portal = portal.Value;
    }

    // Answers the same way whatever happens, so the caller can't learn which emails have accounts.
    public async Task Forgot(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return;

        var user = await _users.FindForLoginAsync(request.Email.Trim(), Portal.System, cancellationToken);
        if (user == null || user.AuthStatus == AuthStatus.Deleted)
            return;

        if (await _outbox.HasQueuedSinceAsync(user.Email, DateTime.UtcNow - ForgotCooldown, cancellationToken))
            return;

        switch (user.AuthStatus)
        {
            case AuthStatus.Active:
                var (entity, token) = ActionToken.New(user.Id, UserActionTokenPurpose.PasswordReset, ActionToken.PasswordResetLifetime, createdBy: null);
                await _emails.QueueAsync(user.Email, user.FullName, new PasswordResetEmail(
                    user.FirstName,
                    _portal.ResetPasswordLink(token),
                    (int)ActionToken.PasswordResetLifetime.TotalMinutes));
                await _users.ReplaceActionTokenAsync(entity, cancellationToken);
                break;
            case AuthStatus.Locked:
                await _emails.QueueAsync(user.Email, user.FullName, new PasswordResetLockedEmail(user.FirstName));
                await _users.TrySaveAsync(cancellationToken);
                break;
            case AuthStatus.Invited:
                await _emails.QueueAsync(user.Email, user.FullName, new PasswordResetInvitedEmail(user.FirstName));
                await _users.TrySaveAsync(cancellationToken);
                break;
        }
    }

    public async Task<LinkOwnerDto> GetReset(string? token, CancellationToken cancellationToken = default)
    {
        var link = await FindOpen(token, cancellationToken);
        return new LinkOwnerDto { FirstName = link.FirstName, Email = link.Email, ExpiresAt = link.ExpiresAt };
    }

    public async Task<ResetPasswordResponse> Reset(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var link = await FindOpen(request.Token, cancellationToken);

        var problem = PasswordPolicy.Problem(request.Password, link.Email);
        if (problem != null)
            throw new UserVisibleException(problem, key: nameof(request.Password));

        await QueueChangedNotice(link.Email, link.FirstName);
        if (!await _users.ResetPasswordAsync(link.TokenId, link.UserId, PasswordHasher.Hash(request.Password), cancellationToken))
        {
            // Lost a race (a parallel reset, or the account changed): report the link's state as it is now.
            await FindOpen(request.Token, cancellationToken);
            throw new ResetLinkException(LinkProblem.Invalid);
        }

        return new ResetPasswordResponse { Email = link.Email };
    }

    public async Task ChangeOwn(ChangePasswordRequest request, string? sessionToken, LoginContext context, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        if (string.IsNullOrWhiteSpace(sessionToken))
            throw new UnauthorizedException();

        var user = await _users.GetBySpec(new UserSpecification { Id = userId, IgnoreQueryFilters = true })
            ?? throw new UnauthorizedException();

        if (!PasswordHasher.Verify(user.PasswordHash, request.CurrentPassword))
        {
            if (LoginLockout.CanLock(user))
            {
                if (await _users.RecordWrongPasswordAsync(user, context, LoginLockout.MaxFailedAttempts, cancellationToken))
                    throw new AccountLockedException(LockReason.TooManyAttempts);
            }
            else
            {
                await _users.RecordFailedLoginAsync(user, context, cancellationToken);
            }
            throw new UserVisibleException("Your current password didn't match.", key: nameof(request.CurrentPassword));
        }

        var problem = PasswordPolicy.Problem(request.NewPassword, user.Email);
        if (problem != null)
            throw new UserVisibleException(problem, key: nameof(request.NewPassword));
        if (PasswordHasher.Verify(user.PasswordHash, request.NewPassword))
            throw new UserVisibleException("Choose a password you aren't using now.", key: nameof(request.NewPassword));

        await QueueChangedNotice(user.Email, user.FirstName);
        if (!await _users.ChangePasswordAsync(userId, PasswordHasher.Hash(request.NewPassword), sessionToken, cancellationToken))
            throw new UnauthorizedException();
    }

    private Task QueueChangedNotice(string email, string firstName)
        => _emails.QueueAsync(email, firstName, new PasswordChangedEmail(firstName, DateTime.UtcNow, _portal.ForgotPasswordLink()));

    private async Task<ActionTokenInfo> FindOpen(string? token, CancellationToken cancellationToken)
    {
        var link = string.IsNullOrWhiteSpace(token)
            ? null
            : await _users.FindActionTokenAsync(ActionToken.Hash(token.Trim()), UserActionTokenPurpose.PasswordReset, cancellationToken);

        var problem = ActionToken.ProblemWith(link, DateTime.UtcNow, AuthStatus.Active, AuthStatus.Locked);
        if (problem != null)
            throw new ResetLinkException(problem.Value);
        return link!;
    }
}
