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
public class AdminUserCreateTests
{
    private const string Password = "Tests-Password-1";
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public AdminUserCreateTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_WithoutAToken_Returns401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/admin/users", Request(NewMarker()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutCreateUsersPermission_Returns403()
    {
        var client = await ClientWithRoleAsync(NewMarker(), isSuper: false, Permissions.UsersRead);

        var response = await client.PostAsJsonAsync("/api/admin/users", Request(NewMarker()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("ForbiddenException", error.GetProperty("type").GetString());
        Assert.Equal("You don't have permission to do this.", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_InvitesTheAdmin_AndEmailsASingleUseLink()
    {
        var marker = NewMarker();
        var client = await _factory.CreateSystemAdminClientAsync();
        var request = Request(marker, email: $"  New.{marker}@Tests.Local ", note: "Welcome <b>aboard</b> & see you soon");

        var response = await client.PostAsJsonAsync("/api/admin/users", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var data = body.RootElement.GetProperty("data");
        var email = $"new.{marker}@tests.local";
        Assert.Equal(email, data.GetProperty("email").GetString());
        Assert.Equal("Invited", data.GetProperty("status").GetString());
        Assert.Equal("Owner", data.GetProperty("roleName").GetString());
        Assert.Equal("Asia/Karachi", data.GetProperty("timeZone").GetString());
        var expiresAt = data.GetProperty("inviteExpiresAt").GetDateTime().ToUniversalTime();
        Assert.InRange(expiresAt, DateTime.UtcNow.AddDays(7).AddMinutes(-5), DateTime.UtcNow.AddDays(7).AddMinutes(1));

        var saved = await FindUserAsync(email);
        Assert.Equal(Portal.System, saved.Portal);
        Assert.Equal(email, saved.UserName);
        Assert.Equal(Roles.SystemOwnerId, saved.RoleId);
        Assert.False(saved.IsSuper);
        Assert.Equal(string.Empty, saved.PasswordHash);
        var invitation = Assert.Single(await TokensForAsync(saved.Id));
        Assert.Equal(UserActionTokenPurpose.Invitation, invitation.Purpose);
        Assert.Matches("^[0-9a-f]{64}$", invitation.TokenHash);
        Assert.Equal(SystemUserSeeder.SystemUserId, invitation.CreatedBy);
        Assert.Null(invitation.UsedAt);
        Assert.Null(invitation.RevokedAt);
        Assert.Equal(expiresAt, invitation.ExpiresAt, TimeSpan.FromMilliseconds(1));

        // The user and the email are saved together; delivering the outbox sends the invitation.
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default);
        var received = await _factory.Mailpit.WaitForMessageToAsync(email, MailTimeout);
        Assert.NotNull(received);
        Assert.Equal("You're invited to the Billing admin portal", received.Subject);
        Assert.Contains("Admin User added you to the Billing admin portal as Owner.", received.Html);
        Assert.Contains("Welcome &lt;b&gt;aboard&lt;/b&gt; &amp; see you soon", received.Html);
        Assert.Contains("expires in 7 days", received.Html);

        // Only the hash is stored: the token in the link hashes to it.
        var link = Regex.Match(received.Html, $@"{Regex.Escape(TestSettings.AdminPortalUrl)}/accept-invitation\?token=([A-Za-z0-9_-]+)");
        Assert.True(link.Success, "The email links to the portal's accept-invitation page.");
        Assert.Equal(invitation.TokenHash, ActionToken.Hash(link.Groups[1].Value));
        Assert.DoesNotContain(link.Groups[1].Value, invitation.TokenHash);
    }

    [Fact]
    public async Task InvitedAdmin_CannotSignIn()
    {
        var marker = NewMarker();
        var client = await _factory.CreateSystemAdminClientAsync();
        var created = await client.PostAsJsonAsync("/api/admin/users", Request(marker));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        foreach (var password in new[] { "", Password })
        {
            using var login = await _factory.CreateClient()
                .PostAsJsonAsync("/api/auth/system/login", new { email = EmailFor(marker), password });
            Assert.NotEqual(HttpStatusCode.OK, login.StatusCode);
        }
    }

    [Fact]
    public async Task EmailTaken_WithoutAToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(EmailFor(NewMarker()))}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EmailTaken_WithoutUsersPermission_Returns403()
    {
        var client = await ClientWithRoleAsync(NewMarker(), isSuper: false);

        var response = await client.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(EmailFor(NewMarker()))}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task EmailTaken_WithReadUsers_CanCheck()
    {
        var client = await ClientWithRoleAsync(NewMarker(), isSuper: false, Permissions.UsersRead);

        var response = await client.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(EmailFor(NewMarker()))}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ReadDataAsync(response)).GetProperty("taken").GetBoolean());
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted, false)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active, false)]
    [InlineData(Portal.System, AuthStatus.Active, true)]
    public async Task EmailTaken_ReportsAnEmailInUse_WithoutIdentifyingTheUser(Portal portal, AuthStatus status, bool differentCase)
    {
        var marker = NewMarker();
        await SaveAsync(NewUser(EmailFor(marker), portal, status));
        var client = await _factory.CreateSystemAdminClientAsync();
        var email = differentCase ? $"  {EmailFor(marker).ToUpperInvariant()} " : EmailFor(marker);

        var response = await client.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(email)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var data = body.RootElement.GetProperty("data");
        Assert.True(data.GetProperty("taken").GetBoolean());
        Assert.Equal(new[] { "taken" }, data.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(1, await CountUsersAsync(EmailFor(marker)));
    }

    [Fact]
    public async Task EmailTaken_AFreeOrBlankEmail_IsNotTaken()
    {
        var client = await _factory.CreateSystemAdminClientAsync();

        var free = await client.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(EmailFor(NewMarker()))}");
        var blank = await client.GetAsync("/api/admin/users/email-taken?email=%20");

        Assert.False((await ReadDataAsync(free)).GetProperty("taken").GetBoolean());
        Assert.False((await ReadDataAsync(blank)).GetProperty("taken").GetBoolean());
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted, false)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active, false)]
    [InlineData(Portal.System, AuthStatus.Active, true)]
    public async Task Create_WithAnEmailAlreadyInUse_Returns400(Portal portal, AuthStatus status, bool differentCase)
    {
        var marker = NewMarker();
        await SaveAsync(NewUser(EmailFor(marker), portal, status));
        var client = await _factory.CreateSystemAdminClientAsync();
        var email = differentCase ? EmailFor(marker).ToUpperInvariant() : EmailFor(marker);

        var response = await client.PostAsJsonAsync("/api/admin/users", Request(marker, email: email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("Email", error.GetProperty("key").GetString());
        Assert.Equal("This email already belongs to an account, including deleted ones. Use a different email.", error.GetProperty("message").GetString());
        Assert.Equal(1, await CountUsersAsync(EmailFor(marker)));
        Assert.Equal(0, await CountOutboxAsync(EmailFor(marker)));
    }

    [Fact]
    public async Task Create_TheSameEmailTwiceAtOnce_CreatesOneAdmin()
    {
        var marker = NewMarker();
        var client = await _factory.CreateSystemAdminClientAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => client.PostAsJsonAsync("/api/admin/users", Request(marker))));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        Assert.Equal(1, await CountUsersAsync(EmailFor(marker)));
        Assert.Equal(1, await CountOutboxAsync(EmailFor(marker)));
    }

    [Fact]
    public async Task Create_SuperRole_NeedsASuperAdmin()
    {
        var marker = NewMarker();
        var client = await ClientWithRoleAsync(marker, isSuper: false, Permissions.UsersRead, Permissions.UsersCreate);

        var owner = await client.PostAsJsonAsync("/api/admin/users", Request(NewMarker(), roleId: Roles.SystemOwnerId));
        var ordinary = await client.PostAsJsonAsync("/api/admin/users", Request(NewMarker(), roleId: await RoleIdAsync(marker)));

        Assert.Equal(HttpStatusCode.BadRequest, owner.StatusCode);
        var error = await FirstErrorAsync(owner);
        Assert.Equal("RoleId", error.GetProperty("key").GetString());
        Assert.Equal("Only a super admin can give the Owner role. Choose another role.", error.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, ordinary.StatusCode);
    }

    [Fact]
    public async Task Create_WithARoleOutsideTheAdminPortal_Returns400()
    {
        var client = await _factory.CreateSystemAdminClientAsync();

        var serviceRole = await client.PostAsJsonAsync("/api/admin/users", Request(NewMarker(), roleId: Roles.ServiceOwnerId));
        var unknownRole = await client.PostAsJsonAsync("/api/admin/users", Request(NewMarker(), roleId: Guid.NewGuid()));

        foreach (var response in new[] { serviceRole, unknownRole })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("RoleId", (await FirstErrorAsync(response)).GetProperty("key").GetString());
        }
    }

    [Fact]
    public async Task Create_ChecksEveryField()
    {
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.PostAsJsonAsync("/api/admin/users", new
        {
            firstName = " ",
            email = "not-an-email",
            timeZone = "Mars/Olympus",
            roleId = Guid.Empty,
            note = new string('x', 501)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var keys = body.RootElement.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("key").GetString())
            .ToHashSet();
        Assert.Equal(new HashSet<string?> { "FirstName", "Email", "TimeZone", "RoleId", "Note" }, keys);
    }

    [Fact]
    public async Task Create_WithoutATimeZone_UsesUtc()
    {
        var marker = NewMarker();
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.PostAsJsonAsync("/api/admin/users", Request(marker, timeZone: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("UTC", (await FindUserAsync(EmailFor(marker))).TimeZone);
    }

    [Fact]
    public async Task Roles_ListsTheAdminPortalRoles()
    {
        var marker = NewMarker();
        await SaveAsync(new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Support {marker}", Code = marker, Description = "Answers customers" });
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.GetAsync("/api/admin/roles");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var roles = body.RootElement.GetProperty("data").EnumerateArray().ToList();
        var owner = Assert.Single(roles, role => role.GetProperty("id").GetGuid() == Roles.SystemOwnerId);
        Assert.True(owner.GetProperty("isSuper").GetBoolean());
        var support = Assert.Single(roles, role => role.GetProperty("name").GetString() == $"Support {marker}");
        Assert.Equal("Answers customers", support.GetProperty("description").GetString());
        Assert.DoesNotContain(roles, role => role.GetProperty("id").GetGuid() == Roles.ServiceOwnerId);
    }

    [Fact]
    public async Task Roles_NeedReadUsersPermission()
    {
        var anonymous = await _factory.CreateClient().GetAsync("/api/admin/roles");
        var noPermission = await (await ClientWithRoleAsync(NewMarker(), isSuper: false)).GetAsync("/api/admin/roles");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noPermission.StatusCode);
    }

    private static string NewMarker() => $"t05{Guid.NewGuid():N}"[..16];

    private static string EmailFor(string marker) => $"invite.{marker}@tests.local";

    private static object Request(string marker, string? email = null, Guid? roleId = null, string? note = null, string? timeZone = "Asia/Karachi") => new
    {
        firstName = "Ayesha",
        lastName = "Raza",
        email = email ?? EmailFor(marker),
        title = "Finance lead",
        phoneNumber = "+92 300 1234567",
        timeZone,
        roleId = roleId ?? Roles.SystemOwnerId,
        note
    };

    private static User NewUser(string email, Portal portal, AuthStatus status, Guid? roleId = null) => new()
    {
        Id = Guid.NewGuid(),
        Portal = portal,
        Email = email,
        UserName = email,
        FirstName = "Existing",
        LastName = "Tester",
        PasswordHash = PasswordHasher.Hash(Password),
        AuthStatus = status,
        RoleId = roleId,
        EmailConfirmed = true
    };

    /// <summary>Signs in as a new Active admin whose role has exactly these permissions; the role's code is the marker.</summary>
    private async Task<HttpClient> ClientWithRoleAsync(string marker, bool isSuper, params string[] permissions)
    {
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Role {marker}", Code = marker, IsSuper = isSuper };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        var user = NewUser($"inviter.{marker}@tests.local", Portal.System, AuthStatus.Active, role.Id);
        await SaveAsync(role, user);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await client.LoginAsync(user.Email, Password));
        return client;
    }

    private async Task<Guid> RoleIdAsync(string code)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles
            .Where(role => role.Code == code)
            .Select(role => role.Id)
            .SingleAsync();
    }

    private async Task SaveAsync(params object[] entities)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.AddRange(entities);
        await context.SaveChangesAsync();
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

    private async Task<int> CountUsersAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .CountAsync(user => user.Email.ToLower() == email.ToLower());
    }

    private async Task<int> CountOutboxAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .CountAsync(message => message.ToEmail.ToLower() == email.ToLower());
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }

    private static async Task<JsonElement> ReadDataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }
}
