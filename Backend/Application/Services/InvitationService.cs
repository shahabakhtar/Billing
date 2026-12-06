using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

public sealed class InvitationService
{
    private readonly IUserRepository _users;

    public InvitationService(IUserRepository users)
    {
        _users = users;
    }

    public async Task<InvitationDto> Get(string? token, CancellationToken cancellationToken = default)
    {
        var invitation = await FindOpen(token, cancellationToken);
        return new InvitationDto
        {
            FirstName = invitation.FirstName,
            Email = invitation.Email,
            ExpiresAt = invitation.ExpiresAt
        };
    }

    public async Task<AcceptInvitationResponse> Accept(AcceptInvitationRequest request, CancellationToken cancellationToken = default)
    {
        var invitation = await FindOpen(request.Token, cancellationToken);

        var problem = PasswordPolicy.Problem(request.Password, invitation.Email);
        if (problem != null)
            throw new UserVisibleException(problem, key: nameof(request.Password));

        if (!await _users.AcceptInvitationAsync(invitation.TokenId, invitation.UserId, PasswordHasher.Hash(request.Password), cancellationToken))
        {
            // Lost a race with a parallel accept: report the link's state as it is now.
            await FindOpen(request.Token, cancellationToken);
            throw new InvitationLinkException(InvitationLinkProblem.Invalid);
        }

        return new AcceptInvitationResponse { Email = invitation.Email };
    }

    private async Task<InvitationTokenInfo> FindOpen(string? token, CancellationToken cancellationToken)
    {
        var invitation = string.IsNullOrWhiteSpace(token)
            ? null
            : await _users.FindInvitationAsync(ActionToken.Hash(token.Trim()), cancellationToken);

        var problem = ProblemWith(invitation, DateTime.UtcNow);
        if (problem != null)
            throw new InvitationLinkException(problem.Value);
        return invitation!;
    }

    public static InvitationLinkProblem? ProblemWith(InvitationTokenInfo? invitation, DateTime now)
    {
        if (invitation == null || invitation.Portal != Portal.System || invitation.UserStatus == AuthStatus.Deleted)
            return InvitationLinkProblem.Invalid;
        if (invitation.UsedAt != null)
            return InvitationLinkProblem.Used;
        if (invitation.RevokedAt != null)
            return InvitationLinkProblem.Replaced;
        if (invitation.UserStatus != AuthStatus.Invited)
            return InvitationLinkProblem.Invalid;
        if (invitation.ExpiresAt <= now)
            return InvitationLinkProblem.Expired;
        return null;
    }
}
