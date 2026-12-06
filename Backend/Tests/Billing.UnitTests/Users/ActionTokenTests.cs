using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Entities;

namespace Billing.UnitTests.Users;

public class ActionTokenTests
{
    [Fact]
    public void Create_GivesAUrlSafeRandomToken_AndItsHash()
    {
        var (token, hash) = ActionToken.Create();
        var (other, _) = ActionToken.Create();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        Assert.NotEqual(token, other);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(hash, ActionToken.Hash(token));
        Assert.NotEqual(hash, ActionToken.Hash(other));
    }

    [Fact]
    public void Issue_AddsAnOpenTokenToTheUser_StoringOnlyTheHash()
    {
        var user = new User { Id = Guid.NewGuid() };
        var inviter = Guid.NewGuid();

        var token = ActionToken.Issue(user, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, inviter);

        var saved = Assert.Single(user.ActionTokens);
        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal(UserActionTokenPurpose.Invitation, saved.Purpose);
        Assert.Equal(ActionToken.Hash(token), saved.TokenHash);
        Assert.Equal(inviter, saved.CreatedBy);
        Assert.Null(saved.UsedAt);
        Assert.Null(saved.RevokedAt);
        Assert.Equal(TimeSpan.FromDays(7), saved.ExpiresAt - saved.CreatedAt);
    }

    [Theory]
    [InlineData("https://billing.example.com")]
    [InlineData("https://billing.example.com/")]
    public void AcceptInvitationLink_PointsAtThePortal(string url)
    {
        var config = new AdminPortalConfig { Url = url };

        Assert.Equal("https://billing.example.com/accept-invitation?token=abc_-1", config.AcceptInvitationLink("abc_-1"));
        Assert.Equal("https://billing.example.com/reset-password?token=abc_-1", config.ResetPasswordLink("abc_-1"));
        Assert.Equal("https://billing.example.com/forgot-password", config.ForgotPasswordLink());
    }

    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private static ActionTokenInfo Link(AuthStatus status = AuthStatus.Active, Portal portal = Portal.System,
        DateTime? usedAt = null, DateTime? revokedAt = null, int expiresInMinutes = 30) => new()
    {
        Portal = portal,
        UserStatus = status,
        UsedAt = usedAt,
        RevokedAt = revokedAt,
        ExpiresAt = Now.AddMinutes(expiresInMinutes)
    };

    [Fact]
    public void ProblemWith_AnOpenLinkForAnAllowedStatus_IsNone()
    {
        Assert.Null(ActionToken.ProblemWith(Link(AuthStatus.Locked), Now, AuthStatus.Active, AuthStatus.Locked));
    }

    [Fact]
    public void ProblemWith_ReportsWhyALinkCantBeUsed()
    {
        Assert.Equal(LinkProblem.Invalid, ActionToken.ProblemWith(null, Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Invalid, ActionToken.ProblemWith(Link(portal: Portal.ServicePortal), Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Invalid, ActionToken.ProblemWith(Link(AuthStatus.Deleted, usedAt: Now), Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Invalid, ActionToken.ProblemWith(Link(AuthStatus.Invited), Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Used, ActionToken.ProblemWith(Link(usedAt: Now, revokedAt: Now), Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Replaced, ActionToken.ProblemWith(Link(revokedAt: Now, expiresInMinutes: -5), Now, AuthStatus.Active));
        Assert.Equal(LinkProblem.Expired, ActionToken.ProblemWith(Link(expiresInMinutes: 0), Now, AuthStatus.Active));
    }
}
