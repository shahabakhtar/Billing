using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Common;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AdminUserDeleteTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminUserDeleteTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Delete_HidesTheAdmin_EndsTheirSessions_AndKeepsTheEmailTaken()
    {
        var role = await SeedRoleAsync(Permissions.UsersRead);
        var user = await SeedAsync(AuthStatus.Active, role.Id);
        var theirClient = await SignedInAsync(user.Email);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(AuthStatus.Deleted, saved.AuthStatus);
        Assert.True(saved.DeletedAt > DateTime.UtcNow.AddMinutes(-1));
        Assert.Equal(SystemUserSeeder.SystemUserId, saved.DeletedBy);
        Assert.Equal(0, await CountSessionsAsync(user.Id));

        Assert.Equal(HttpStatusCode.Unauthorized, (await theirClient.GetAsync($"/api/admin/users/{user.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/users/{user.Id}")).StatusCode);
        using var signIn = await _factory.CreateClient().PostAsJsonAsync("/api/auth/system/login", new { email = user.Email, password = Password });
        Assert.NotEqual(HttpStatusCode.OK, signIn.StatusCode);
        using var taken = await admin.GetAsync($"/api/admin/users/email-taken?email={Uri.EscapeDataString(user.Email)}");
        Assert.True((await taken.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("taken").GetBoolean());
    }

    [Fact]
    public async Task Delete_OfALockedAdmin_NeedsNoUnlock()
    {
        var user = await SeedAsync(AuthStatus.Locked, configure: entity =>
        {
            entity.LockReason = LockReason.LockedByAdmin;
            entity.LockedAt = DateTime.UtcNow.AddHours(-1);
        });
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(AuthStatus.Deleted, saved.AuthStatus);
        Assert.Null(saved.LockReason);
        Assert.Null(saved.LockedAt);
    }

    [Fact]
    public async Task Delete_CancelsTheAdminsOpenCodes()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var (code, _) = ActionToken.New(user.Id, UserActionTokenPurpose.PasswordReset, TimeSpan.FromHours(1), createdBy: null);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.UserActionTokens.Add(code);
            await context.SaveChangesAsync();
        }
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var check = _factory.Services.CreateScope();
        var saved = await check.ServiceProvider.GetRequiredService<AppDbContext>().UserActionTokens.AsNoTracking().SingleAsync(token => token.Id == code.Id);
        Assert.NotNull(saved.RevokedAt);
    }

    [Fact]
    public async Task Delete_Yourself_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{SystemUserSeeder.SystemUserId}");

        await AssertRefusedAsync(response, "You can't delete yourself.");
    }

    [Fact]
    public async Task Delete_OfASuperAdmin_IsRefused_WhetherTheUserOrTheRoleIsSuper()
    {
        var byRole = await SeedAsync(AuthStatus.Active, Roles.SystemOwnerId);
        var byFlag = await SeedAsync(AuthStatus.Active, configure: entity => entity.IsSuper = true);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var roleResponse = await admin.DeleteAsync($"/api/admin/users/{byRole.Id}");
        using var flagResponse = await admin.DeleteAsync($"/api/admin/users/{byFlag.Id}");

        await AssertRefusedAsync(roleResponse, "Delete Tester is a super admin and can't be deleted.");
        await AssertRefusedAsync(flagResponse, "Delete Tester is a super admin and can't be deleted.");
        Assert.Equal(AuthStatus.Active, (await FindUserAsync(byRole.Id)).AuthStatus);
    }

    [Fact]
    public async Task Delete_OfAnInvitedAdmin_PointsToCancel()
    {
        var user = await SeedAsync(AuthStatus.Invited);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        await AssertRefusedAsync(response, "Delete Tester hasn't joined yet. Cancel the invitation instead.");
        Assert.Equal(AuthStatus.Invited, (await FindUserAsync(user.Id)).AuthStatus);
    }

    [Fact]
    public async Task Delete_NeedsDeleteUsers()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var updater = await SignedInAsync((await SeedAsync(AuthStatus.Active, (await SeedRoleAsync(Permissions.UsersRead, Permissions.UsersUpdate)).Id)).Email);
        var deleter = await SignedInAsync((await SeedAsync(AuthStatus.Active, (await SeedRoleAsync(Permissions.UsersRead, Permissions.UsersDelete)).Id)).Email);

        using var refused = await updater.DeleteAsync($"/api/admin/users/{user.Id}");
        using var allowed = await deleter.DeleteAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active)]
    public async Task Delete_Returns404_ForDeletedOrNonAdminUsers(Portal portal, AuthStatus status)
    {
        var user = await SeedAsync(status, portal: portal);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal(message, body.RootElement.GetProperty("errors")[0].GetProperty("message").GetString());
    }

    private async Task<User> SeedAsync(AuthStatus status, Guid? roleId = null, Portal portal = Portal.System, Action<User>? configure = null)
    {
        var email = $"delete.{Guid.NewGuid():N}@tests.local";
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = portal,
            Email = email,
            UserName = email,
            FirstName = "Delete",
            LastName = "Tester",
            PasswordHash = PasswordHasher.Hash(Password),
            AuthStatus = status,
            RoleId = roleId
        };
        configure?.Invoke(user);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<Role> SeedRoleAsync(params string[] permissions)
    {
        var code = $"t9a{Guid.NewGuid():N}"[..16];
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"Role {code}", Code = code };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Roles.Add(role);
        await context.SaveChangesAsync();
        return role;
    }

    private async Task<HttpClient> SignedInAsync(string email)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, Password));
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

    private async Task<int> CountSessionsAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserLoginTokens
            .IgnoreQueryFilters()
            .CountAsync(token => token.UserId == userId);
    }
}
