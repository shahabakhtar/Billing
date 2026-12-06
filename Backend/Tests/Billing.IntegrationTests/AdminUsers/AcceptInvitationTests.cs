using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Billing.Application.Common;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AcceptInvitationTests
{
    private const string NewPassword = "Teal-Harbour-42";
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public AcceptInvitationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task InvitedAdmin_FollowsTheEmailedLink_SetsAPassword_AndSignsIn()
    {
        var marker = NewMarker();
        var email = $"invitee.{marker}@tests.local";
        var admin = await _factory.CreateSystemAdminClientAsync();
        var invited = await admin.PostAsJsonAsync("/api/admin/users", new { firstName = "Ayesha", email, roleId = Roles.SystemOwnerId });
        Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
        var token = await TokenFromEmailAsync(email);

        using var check = await GetAsync(token);
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        var invitation = (await check.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal("Ayesha", invitation.GetProperty("firstName").GetString());
        Assert.Equal(email, invitation.GetProperty("email").GetString());

        using var accepted = await AcceptAsync(token, NewPassword);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(email, (await accepted.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("email").GetString());

        using var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/system/login", new { email, password = NewPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var user = (await login.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("user");
        var permissions = user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()).ToList();
        Assert.Contains(Permissions.UsersCreate, permissions);

        var saved = await FindUserAsync(email);
        Assert.Equal(AuthStatus.Active, saved.AuthStatus);
        Assert.True(saved.EmailConfirmed);
        Assert.NotNull(Assert.Single(await TokensForAsync(saved.Id)).UsedAt);
    }

    [Fact]
    public async Task Get_SaysWhoTheInvitationIsFor()
    {
        var (user, token) = await InviteAsync();

        using var response = await GetAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal(user.FirstName, data.GetProperty("firstName").GetString());
        Assert.Equal(user.Email, data.GetProperty("email").GetString());
        Assert.True(data.GetProperty("expiresAt").GetDateTime() > DateTime.UtcNow.AddDays(6));
        Assert.Equal(["firstName", "email", "expiresAt"], data.EnumerateObject().Select(property => property.Name).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-real-token")]
    public async Task UnknownOrMissingToken_IsInvalid(string token)
    {
        using var get = await GetAsync(token);
        using var accept = await AcceptAsync(token, NewPassword);

        await AssertLinkProblemAsync(get, "Invalid");
        await AssertLinkProblemAsync(accept, "Invalid");
    }

    [Fact]
    public async Task ExpiredInvitation_IsRejected()
    {
        var (user, token) = await InviteAsync(expiresAt: DateTime.UtcNow.AddMinutes(-1));

        using var get = await GetAsync(token);
        using var accept = await AcceptAsync(token, NewPassword);

        await AssertLinkProblemAsync(get, "Expired");
        await AssertLinkProblemAsync(accept, "Expired");
        Assert.Equal(AuthStatus.Invited, (await FindUserAsync(user.Email)).AuthStatus);
    }

    [Fact]
    public async Task Accept_UsesTheToken_SoTheLinkWorksOnce()
    {
        var (_, token) = await InviteAsync();

        using var first = await AcceptAsync(token, NewPassword);
        using var second = await AcceptAsync(token, "Another-Password-9");
        using var get = await GetAsync(token);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertLinkProblemAsync(second, "Used");
        await AssertLinkProblemAsync(get, "Used");
    }

    [Fact]
    public async Task Accept_CancelsTheOtherOpenInvitations()
    {
        var (user, older) = await InviteAsync();
        var newer = await AddInvitationAsync(user.Id);

        using var accepted = await AcceptAsync(newer, NewPassword);
        using var oldLink = await GetAsync(older);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        await AssertLinkProblemAsync(oldLink, "Replaced");
    }

    [Fact]
    public async Task CancelledInvitation_IsReplaced()
    {
        var (_, token) = await InviteAsync(revoked: true);

        using var get = await GetAsync(token);
        using var accept = await AcceptAsync(token, NewPassword);

        await AssertLinkProblemAsync(get, "Replaced");
        await AssertLinkProblemAsync(accept, "Replaced");
    }

    [Theory]
    [InlineData(AuthStatus.Deleted)]
    [InlineData(AuthStatus.Locked)]
    public async Task Invitation_ForAnAccountNoLongerInvited_IsInvalid(AuthStatus status)
    {
        var (user, token) = await InviteAsync(status: status);

        using var accept = await AcceptAsync(token, NewPassword);

        await AssertLinkProblemAsync(accept, "Invalid");
        Assert.Equal(status, (await FindUserAsync(user.Email)).AuthStatus);
    }

    [Theory]
    [InlineData("", "Enter a password.")]
    [InlineData("short1!", "Use at least 8 characters.")]
    [InlineData("password123", "This password is too common. Choose one that's harder to guess.")]
    [InlineData("{name}-2026!", "Don't use your email in your password.")]
    public async Task Accept_RejectsAWeakPassword_AndKeepsTheInvitationOpen(string password, string message)
    {
        var (user, token) = await InviteAsync();

        using var response = await AcceptAsync(token, password.Replace("{name}", user.Email.Split('@')[0]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("Password", error.GetProperty("key").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
        using var stillOpen = await GetAsync(token);
        Assert.Equal(HttpStatusCode.OK, stillOpen.StatusCode);
    }

    [Fact]
    public async Task ParallelAccepts_ActivateTheAccountOnce()
    {
        var (user, token) = await InviteAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(index => AcceptAsync(token, $"{NewPassword}-{index}")));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        Assert.Equal(AuthStatus.Active, (await FindUserAsync(user.Email)).AuthStatus);
    }

    private static string NewMarker() => $"t06{Guid.NewGuid():N}"[..16];

    private Task<HttpResponseMessage> GetAsync(string token)
        => _factory.CreateClient().GetAsync($"/api/auth/invitation?token={Uri.EscapeDataString(token)}");

    private Task<HttpResponseMessage> AcceptAsync(string token, string password)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/invitation/accept", new { token, password });

    private static async Task AssertLinkProblemAsync(HttpResponseMessage response, string problem)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("InvitationLink", error.GetProperty("type").GetString());
        Assert.Equal(problem, error.GetProperty("key").GetString());
    }

    private async Task<(User User, string Token)> InviteAsync(
        DateTime? expiresAt = null, bool revoked = false, AuthStatus status = AuthStatus.Invited)
    {
        var marker = NewMarker();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Email = $"invitee.{marker}@tests.local",
            UserName = $"invitee.{marker}@tests.local",
            FirstName = "Invitee",
            LastName = "Tester",
            AuthStatus = status,
            RoleId = Roles.SystemOwnerId
        };
        var token = ActionToken.Issue(user, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, createdBy: null);
        var saved = user.ActionTokens[0];
        if (expiresAt != null)
            saved.ExpiresAt = expiresAt.Value;
        if (revoked)
            saved.RevokedAt = DateTime.UtcNow;

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return (user, token);
    }

    private async Task<string> AddInvitationAsync(Guid userId)
    {
        var (token, hash) = ActionToken.Create();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.UserActionTokens.Add(new UserActionToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = UserActionTokenPurpose.Invitation,
            TokenHash = hash,
            ExpiresAt = DateTime.UtcNow.Add(ActionToken.InvitationLifetime)
        });
        await context.SaveChangesAsync();
        return token;
    }

    private async Task<string> TokenFromEmailAsync(string email)
    {
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default);
        var received = await _factory.Mailpit.WaitForMessageToAsync(email, MailTimeout);
        Assert.NotNull(received);
        var link = Regex.Match(received.Html, @"/accept-invitation\?token=([A-Za-z0-9_-]+)");
        Assert.True(link.Success, "The invitation email has an accept link.");
        return link.Groups[1].Value;
    }

    private async Task<User> FindUserAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(user => user.Email == email);
    }

    private async Task<List<UserActionToken>> TokensForAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserActionTokens
            .AsNoTracking()
            .Where(token => token.UserId == userId)
            .ToListAsync();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
