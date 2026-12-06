using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.Seeders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AdminUserLockTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminUserLockTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Lock_LocksTheAdmin_AndEndsTheirSessionsAtOnce()
    {
        var role = await SeedRoleAsync(Permissions.UsersRead);
        var user = await SeedAsync(AuthStatus.Active, role.Id);
        var theirClient = await SignedInAsync(user.Email);
        Assert.Equal(HttpStatusCode.OK, (await theirClient.GetAsync($"/api/admin/users/{user.Id}")).StatusCode);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/lock", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal("Locked", data.GetProperty("status").GetString());
        Assert.Equal("LockedByAdmin", data.GetProperty("lockReason").GetString());
        Assert.True(data.GetProperty("lockedAt").GetDateTime() > DateTime.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await theirClient.GetAsync($"/api/admin/users/{user.Id}")).StatusCode);
        Assert.Equal(0, await CountSessionsAsync(user.Id));
        using var signIn = await _factory.CreateClient().PostAsJsonAsync("/api/auth/system/login", new { email = user.Email, password = Password });
        Assert.Equal(HttpStatusCode.Locked, signIn.StatusCode);
        Assert.Equal("LockedByAdmin", (await FirstErrorAsync(signIn)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task Unlock_ReopensTheAccount_AndResetsFailedSignIns()
    {
        var user = await SeedAsync(AuthStatus.Locked, configure: entity =>
        {
            entity.LockReason = LockReason.TooManyAttempts;
            entity.LockedAt = DateTime.UtcNow.AddHours(-1);
            entity.FailedLoginCount = 5;
        });
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/unlock", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(AuthStatus.Active, saved.AuthStatus);
        Assert.Null(saved.LockReason);
        Assert.Null(saved.LockedAt);
        Assert.Equal(0, saved.FailedLoginCount);
        Assert.False(string.IsNullOrEmpty(await _factory.CreateClient().LoginAsync(user.Email, Password)));
    }

    [Fact]
    public async Task Lock_Yourself_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{SystemUserSeeder.SystemUserId}/lock", null);

        await AssertRefusedAsync(response, "You can't lock yourself.");
    }

    [Fact]
    public async Task Lock_OfASuperAdmin_IsRefused_WhetherTheUserOrTheRoleIsSuper()
    {
        var ownerRole = await SeedAsync(AuthStatus.Active, Roles.SystemOwnerId);
        var superUser = await SeedAsync(AuthStatus.Active, configure: entity => entity.IsSuper = true);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var byRole = await admin.PostAsync($"/api/admin/users/{ownerRole.Id}/lock", null);
        using var byFlag = await admin.PostAsync($"/api/admin/users/{superUser.Id}/lock", null);

        await AssertRefusedAsync(byRole, "Lock Tester is a super admin and can't be locked.");
        await AssertRefusedAsync(byFlag, "Lock Tester is a super admin and can't be locked.");
        Assert.Equal(AuthStatus.Active, (await FindUserAsync(ownerRole.Id)).AuthStatus);
    }

    [Theory]
    [InlineData(AuthStatus.Invited, "Lock Tester hasn't joined yet. Cancel the invitation instead.")]
    [InlineData(AuthStatus.Locked, "Lock Tester is already locked.")]
    public async Task Lock_OfAnAdminWhoIsNotActive_IsRefused(AuthStatus status, string message)
    {
        var user = await SeedAsync(status);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/lock", null);

        await AssertRefusedAsync(response, message);
    }

    [Fact]
    public async Task Unlock_OfAnAdminWhoIsNotLocked_IsRefused()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsync($"/api/admin/users/{user.Id}/unlock", null);

        await AssertRefusedAsync(response, "Lock Tester isn't locked.");
    }

    [Fact]
    public async Task LockAndUnlock_NeedUpdateUsers()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var role = await SeedRoleAsync(Permissions.UsersRead, Permissions.UsersCreate);
        var editor = await SeedAsync(AuthStatus.Active, role.Id);
        var client = await SignedInAsync(editor.Email);

        using var lockResponse = await client.PostAsync($"/api/admin/users/{user.Id}/lock", null);
        using var unlockResponse = await client.PostAsync($"/api/admin/users/{user.Id}/unlock", null);

        Assert.Equal(HttpStatusCode.Forbidden, lockResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unlockResponse.StatusCode);
        Assert.Equal(AuthStatus.Active, (await FindUserAsync(user.Id)).AuthStatus);
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active)]
    public async Task LockAndUnlock_Return404_ForDeletedOrNonAdminUsers(Portal portal, AuthStatus status)
    {
        var user = await SeedAsync(status, portal: portal);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var lockResponse = await admin.PostAsync($"/api/admin/users/{user.Id}/lock", null);
        using var unlockResponse = await admin.PostAsync($"/api/admin/users/{user.Id}/unlock", null);

        Assert.Equal(HttpStatusCode.NotFound, lockResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unlockResponse.StatusCode);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    private async Task<User> SeedAsync(AuthStatus status, Guid? roleId = null, Portal portal = Portal.System, Action<User>? configure = null)
    {
        var email = $"lock.{Guid.NewGuid():N}@tests.local";
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = portal,
            Email = email,
            UserName = email,
            FirstName = "Lock",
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
        var code = $"t09{Guid.NewGuid():N}"[..16];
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

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
