using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Billing.Application.Common;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class InvitationResendCancelTests
{
    private const string Password = "Tests-Password-1";
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public InvitationResendCancelTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Resend_SendsANewLink_AndTheOldOneStopsWorking()
    {
        var (user, oldToken) = await SeedAsync(AuthStatus.Invited, sentAgo: TimeSpan.FromMinutes(2));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expiresAt = (await response.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("inviteExpiresAt").GetDateTime().ToUniversalTime();
        Assert.InRange(expiresAt, DateTime.UtcNow.AddDays(7).AddMinutes(-5), DateTime.UtcNow.AddDays(7).AddMinutes(1));

        var tokens = await TokensForAsync(user.Id);
        Assert.Equal(2, tokens.Count);
        var newest = Assert.Single(tokens, token => token.RevokedAt == null);
        Assert.Equal(SystemUserSeeder.SystemUserId, newest.CreatedBy);

        var newToken = await TokenFromEmailAsync(user.Email);
        Assert.Equal(newest.TokenHash, ActionToken.Hash(newToken));
        using var oldLink = await _factory.CreateClient().GetAsync($"/api/auth/invitation?token={oldToken}");
        using var newLink = await _factory.CreateClient().GetAsync($"/api/auth/invitation?token={newToken}");
        Assert.Equal("Replaced", (await FirstErrorAsync(oldLink)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, newLink.StatusCode);
    }

    [Fact]
    public async Task Resend_RevivesAnExpiredInvitation()
    {
        var (user, _) = await SeedAsync(AuthStatus.Invited, sentAgo: TimeSpan.FromDays(8));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Assert.Single(await TokensForAsync(user.Id), token => token.RevokedAt == null && token.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Resend_WithinAMinute_IsRefused()
    {
        var (user, _) = await SeedAsync(AuthStatus.Invited, sentAgo: TimeSpan.FromSeconds(10));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Wait a minute before sending another invitation.", (await FirstErrorAsync(response)).GetProperty("message").GetString());
        Assert.Single(await TokensForAsync(user.Id));
    }

    [Fact]
    public async Task Resend_ForAnAdminWhoJoined_IsRefused()
    {
        var (user, _) = await SeedAsync(AuthStatus.Active, sentAgo: TimeSpan.FromDays(1));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invitee Tester has already joined, so there is no invitation to resend.",
            (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Cancel_DeletesTheInvitedAdmin_AndFreesTheEmail()
    {
        var (user, token) = await SeedAsync(AuthStatus.Invited, sentAgo: TimeSpan.FromMinutes(5));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}/invitation");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await CountUsersAsync(user.Id));
        Assert.Empty(await TokensForAsync(user.Id));
        using var taken = await admin.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(user.Email)}");
        Assert.False((await taken.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("taken").GetBoolean());
        using var link = await _factory.CreateClient().GetAsync($"/api/auth/invitation?token={token}");
        Assert.Equal("Invalid", (await FirstErrorAsync(link)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task Cancel_ForAnAdminWhoJoined_IsRefused()
    {
        var (user, _) = await SeedAsync(AuthStatus.Active, sentAgo: TimeSpan.FromDays(1));
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}/invitation");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invitee Tester has already joined, so the invitation can't be cancelled.",
            (await FirstErrorAsync(response)).GetProperty("message").GetString());
        Assert.Equal(1, await CountUsersAsync(user.Id));
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Invited)]
    public async Task ResendAndCancel_Return404_ForDeletedOrNonAdminUsers(Portal portal, AuthStatus status)
    {
        var (user, _) = await SeedAsync(status, sentAgo: TimeSpan.FromDays(1), portal: portal);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var resend = await admin.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);
        using var cancel = await admin.DeleteAsync($"/api/admin/users/{user.Id}/invitation");
        using var unknown = await admin.PostAsync($"/api/admin/users/{Guid.NewGuid()}/invitation/resend", null);

        Assert.Equal(HttpStatusCode.NotFound, resend.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(1, await CountUsersAsync(user.Id));
    }

    [Fact]
    public async Task ResendAndCancel_NeedCreateUsers()
    {
        var (user, _) = await SeedAsync(AuthStatus.Invited, sentAgo: TimeSpan.FromDays(1));
        var reader = await ClientWithPermissionsAsync(Permissions.UsersRead);

        using var resend = await reader.PostAsync($"/api/admin/users/{user.Id}/invitation/resend", null);
        using var cancel = await reader.DeleteAsync($"/api/admin/users/{user.Id}/invitation");

        Assert.Equal(HttpStatusCode.Forbidden, resend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
        Assert.Equal(1, await CountUsersAsync(user.Id));
    }

    private static string NewMarker() => $"t07{Guid.NewGuid():N}"[..16];

    private async Task<(User User, string Token)> SeedAsync(AuthStatus status, TimeSpan sentAgo, Portal portal = Portal.System)
    {
        var marker = NewMarker();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = portal,
            Email = $"invitee.{marker}@tests.local",
            UserName = $"invitee.{marker}@tests.local",
            FirstName = "Invitee",
            LastName = "Tester",
            AuthStatus = status,
            RoleId = portal == Portal.System ? Roles.SystemOwnerId : null
        };
        var token = ActionToken.Issue(user, UserActionTokenPurpose.Invitation, ActionToken.InvitationLifetime, createdBy: null);
        var invitation = user.ActionTokens[0];
        var sentAt = DateTime.UtcNow - sentAgo;
        invitation.ExpiresAt = sentAt + ActionToken.InvitationLifetime;

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        // SaveChanges stamps CreatedAt with now; put back the time the invitation was sent.
        await context.UserActionTokens.Where(saved => saved.Id == invitation.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(saved => saved.CreatedAt, sentAt));
        return (user, token);
    }

    private async Task<HttpClient> ClientWithPermissionsAsync(params string[] permissions)
    {
        var marker = NewMarker();
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Role {marker}", Code = marker };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        var email = $"reader.{marker}@tests.local";
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Email = email,
            UserName = email,
            FirstName = "Reader",
            PasswordHash = PasswordHasher.Hash(Password),
            AuthStatus = AuthStatus.Active,
            RoleId = role.Id
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.AddRange(role, user);
            await context.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, Password));
        return client;
    }

    private async Task<string> TokenFromEmailAsync(string email)
    {
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default);
        var received = await _factory.Mailpit.WaitForMessageToAsync(email, MailTimeout);
        Assert.NotNull(received);
        var link = Regex.Match(received.Html, @"/accept-invitation\?token=([A-Za-z0-9_-]+)");
        Assert.True(link.Success);
        return link.Groups[1].Value;
    }

    private async Task<List<UserActionToken>> TokensForAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserActionTokens
            .AsNoTracking()
            .Where(token => token.UserId == userId)
            .ToListAsync();
    }

    private async Task<int> CountUsersAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .CountAsync(user => user.Id == id);
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
