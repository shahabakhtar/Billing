using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AdminUserUpdateTests
{
    private const string Password = "Tests-Password-1";
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public AdminUserUpdateTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Update_ChangesTheProfile()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email) with
        {
            firstName = " Zara ",
            lastName = "Khan",
            title = "Head of finance",
            phoneNumber = "+92 300 7654321",
            timeZone = "Europe/London",
            color = "#0d9488"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal("Zara", data.GetProperty("firstName").GetString());
        Assert.Equal("Khan", data.GetProperty("lastName").GetString());
        Assert.Equal("Head of finance", data.GetProperty("title").GetString());
        Assert.Equal("+92 300 7654321", data.GetProperty("phoneNumber").GetString());
        Assert.Equal("Europe/London", data.GetProperty("timeZone").GetString());
        Assert.Equal("#0D9488", data.GetProperty("color").GetString());
        Assert.Equal(user.Email, data.GetProperty("email").GetString());
        Assert.Equal(0, await CountOutboxAsync(user.Email));
    }

    [Fact]
    public async Task Update_ChangesTheEmailAtOnce_AndTellsTheOldAddress()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var newEmail = $"moved.{Guid.NewGuid():N}@tests.local";
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request($" {newEmail.ToUpperInvariant()} "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(newEmail, saved.Email);
        Assert.Equal(newEmail, saved.UserName);
        Assert.False(string.IsNullOrEmpty(await _factory.CreateClient().LoginAsync(newEmail, Password)));

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default);
        var notice = await _factory.Mailpit.WaitForMessageToAsync(user.Email, MailTimeout);
        Assert.NotNull(notice);
        Assert.Equal("Your Billing admin email was changed", notice.Subject);
        Assert.Contains("Admin User changed the email you use to sign in to the Billing admin portal", notice.Html);
        Assert.Contains(newEmail, notice.Html);
        Assert.Equal(0, await CountOutboxAsync(newEmail));
    }

    [Fact]
    public async Task Update_WorksWhileLocked_AndKeepsTheLock()
    {
        var user = await SeedAsync(AuthStatus.Locked);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email) with { firstName = "Still" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal("Still", saved.FirstName);
        Assert.Equal(AuthStatus.Locked, saved.AuthStatus);
    }

    [Fact]
    public async Task Update_OfAnInvitedAdmin_KeepsTheEmail_ButChangesTheRest()
    {
        var user = await SeedAsync(AuthStatus.Invited);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var emailChange = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request($"other.{Guid.NewGuid():N}@tests.local"));
        using var nameChange = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email) with { firstName = "Renamed" });

        Assert.Equal(HttpStatusCode.BadRequest, emailChange.StatusCode);
        var error = await FirstErrorAsync(emailChange);
        Assert.Equal("Email", error.GetProperty("key").GetString());
        Assert.Equal("You can change the email once Existing Tester has joined. To fix a typo, cancel the invitation and invite again.",
            error.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, nameChange.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(user.Email, saved.Email);
        Assert.Equal("Renamed", saved.FirstName);
    }

    [Fact]
    public async Task Update_ToAnEmailInUse_Returns400()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var other = await SeedAsync(AuthStatus.Deleted);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(other.Email.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Email", (await FirstErrorAsync(response)).GetProperty("key").GetString());
        Assert.Equal(user.Email, (await FindUserAsync(user.Id)).Email);
    }

    [Fact]
    public async Task Update_OfASuperAdmin_NeedsASuperAdmin()
    {
        var owner = await SeedAsync(AuthStatus.Active, Roles.SystemOwnerId);
        var editor = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.UsersUpdate);
        var superAdmin = await _factory.CreateSystemAdminClientAsync();

        using var refused = await editor.PutAsJsonAsync($"/api/admin/users/{owner.Id}", Request(owner.Email) with { firstName = "Hijacked" });
        using var allowed = await superAdmin.PutAsJsonAsync($"/api/admin/users/{owner.Id}", Request(owner.Email) with { firstName = "Renamed" });

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var error = await FirstErrorAsync(refused);
        Assert.Equal("ForbiddenException", error.GetProperty("type").GetString());
        Assert.Equal("Only a super admin can edit a super admin.", error.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Update_OfAnOrdinaryAdmin_WorksWithUpdateUsers()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var editor = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.UsersUpdate);

        using var response = await editor.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email) with { firstName = "Edited" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_NeedsUpdateUsers()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var reader = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.UsersCreate);

        using var response = await reader.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_ChecksTheFields()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request("not-an-email") with
        {
            firstName = "",
            timeZone = "Mars/Olympus",
            color = "#FF0000"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var keys = body.RootElement.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("key").GetString()).ToHashSet();
        Assert.Equal(new HashSet<string?> { "FirstName", "Email", "TimeZone", "Color" }, keys);
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active)]
    public async Task Update_Returns404_ForDeletedOrNonAdminUsers(Portal portal, AuthStatus status)
    {
        var user = await SeedAsync(status, portal: portal);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}", Request(user.Email));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_GivesTheNewAdminAPaletteColour()
    {
        var email = $"colour.{Guid.NewGuid():N}@tests.local";
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/users", new { firstName = "Colour", email, roleId = Roles.SystemOwnerId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var color = (await response.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("color").GetString();
        Assert.Contains(color, AvatarColors.All);
    }

    private sealed record ProfileRequest(
        string firstName, string? lastName, string email, string? title, string? phoneNumber, string? timeZone, string color);

    private static ProfileRequest Request(string email)
        => new("Existing", "Tester", email, null, null, "UTC", "#2563EB");

    private async Task<User> SeedAsync(AuthStatus status, Guid? roleId = null, Portal portal = Portal.System)
    {
        var email = $"edit.{Guid.NewGuid():N}@tests.local";
        var user = new User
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
            Color = "#2563EB"
        };
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<HttpClient> ClientWithPermissionsAsync(params string[] permissions)
    {
        var marker = $"t08{Guid.NewGuid():N}"[..16];
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Role {marker}", Code = marker };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        var user = await SeedAsync(AuthStatus.Active);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.Roles.Add(role);
            await context.SaveChangesAsync();
            await context.Users.Where(saved => saved.Id == user.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(saved => saved.RoleId, role.Id));
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(user.Email, Password));
        return client;
    }

    private async Task<User> FindUserAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(user => user.Id == id);
    }

    private async Task<int> CountOutboxAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .CountAsync(message => message.ToEmail == email);
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
