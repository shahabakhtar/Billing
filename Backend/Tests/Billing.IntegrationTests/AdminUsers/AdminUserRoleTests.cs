using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AdminUserRoleTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminUserRoleTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ChangeRole_GivesTheNewPermissions_OnTheNextRequest_WithoutSigningOut()
    {
        var reader = await SeedRoleAsync($"Reader {NewMarker()}", Permissions.UsersRead);
        var planner = await SeedRoleAsync($"Planner {NewMarker()}", Permissions.PlansRead);
        var target = await SeedUserAsync(reader.Id);
        var holder = await SignedInAsync(target.Email);
        Assert.Equal(HttpStatusCode.OK, (await holder.PostAsJsonAsync("/api/admin/users/list", new { })).StatusCode);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = planner.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal(planner.Id, data.GetProperty("roleId").GetGuid());
        Assert.Equal(planner.Name, data.GetProperty("roleName").GetString());
        Assert.Equal(planner.Id, await RoleOfAsync(target.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await holder.PostAsJsonAsync("/api/admin/users/list", new { })).StatusCode);
    }

    [Theory]
    [InlineData(AuthStatus.Invited)]
    [InlineData(AuthStatus.Locked)]
    public async Task ChangeRole_WorksForInvitedAndLockedAdmins(AuthStatus status)
    {
        var from = await SeedRoleAsync($"From {NewMarker()}");
        var to = await SeedRoleAsync($"To {NewMarker()}");
        var target = await SeedUserAsync(from.Id, status);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = to.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to.Id, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ChangeRole_OfYourself_IsRefused()
    {
        var own = await SeedRoleAsync($"Own {NewMarker()}", Permissions.UsersRead, Permissions.UsersUpdate);
        var other = await SeedRoleAsync($"Other {NewMarker()}");
        var me = await SeedUserAsync(own.Id);
        var client = await SignedInAsync(me.Email);

        using var response = await client.PutAsJsonAsync($"/api/admin/users/{me.Id}/role", new { roleId = other.Id });

        var error = await AssertRefusedAsync(response, "You can't change your own role. Ask another admin to change it.");
        Assert.Equal("RoleId", error.GetProperty("key").GetString());
        Assert.Equal(own.Id, await RoleOfAsync(me.Id));
    }

    [Fact]
    public async Task ChangeRole_ToTheOwnerRole_NeedsASuperAdmin()
    {
        var from = await SeedRoleAsync($"From {NewMarker()}");
        var target = await SeedUserAsync(from.Id);
        var editor = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.UsersUpdate);
        var owner = await _factory.CreateSystemAdminClientAsync();

        using var refused = await editor.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = Roles.SystemOwnerId });
        await AssertRefusedAsync(refused, "Only a super admin can give the Owner role. Choose another role.");
        Assert.Equal(from.Id, await RoleOfAsync(target.Id));

        using var allowed = await owner.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = Roles.SystemOwnerId });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(Roles.SystemOwnerId, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ChangeRole_OfASuperAdmin_NeedsASuperAdmin()
    {
        var to = await SeedRoleAsync($"To {NewMarker()}");
        var target = await SeedUserAsync(Roles.SystemOwnerId);
        var editor = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.UsersUpdate);
        var owner = await _factory.CreateSystemAdminClientAsync();

        using var refused = await editor.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = to.Id });
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(Roles.SystemOwnerId, await RoleOfAsync(target.Id));

        using var allowed = await owner.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = to.Id });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(to.Id, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ChangeRole_ToAnUnknownOrOtherPortalRole_IsRefused()
    {
        var from = await SeedRoleAsync($"From {NewMarker()}");
        var target = await SeedUserAsync(from.Id);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var unknown = await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = Guid.NewGuid() });
        using var otherPortal = await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = Roles.ServiceOwnerId });

        Assert.Equal("RoleId", (await AssertRefusedAsync(unknown, "Choose one of the listed roles.")).GetProperty("key").GetString());
        await AssertRefusedAsync(otherPortal, "Choose one of the listed roles.");
        Assert.Equal(from.Id, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ChangeRole_Returns404_ForDeletedOrUnknownAdmins()
    {
        var from = await SeedRoleAsync($"From {NewMarker()}");
        var to = await SeedRoleAsync($"To {NewMarker()}");
        var deleted = await SeedUserAsync(from.Id, AuthStatus.Deleted);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var deletedResponse = await admin.PutAsJsonAsync($"/api/admin/users/{deleted.Id}/role", new { roleId = to.Id });
        using var unknownResponse = await admin.PutAsJsonAsync($"/api/admin/users/{Guid.NewGuid()}/role", new { roleId = to.Id });

        Assert.Equal(HttpStatusCode.NotFound, deletedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Equal(from.Id, await RoleOfAsync(deleted.Id));
    }

    [Fact]
    public async Task ChangeRole_NeedsUpdateUsers()
    {
        var from = await SeedRoleAsync($"From {NewMarker()}");
        var to = await SeedRoleAsync($"To {NewMarker()}");
        var target = await SeedUserAsync(from.Id);
        var reader = await ClientWithPermissionsAsync(Permissions.UsersRead, Permissions.RolesRead, Permissions.RolesUpdate);

        using var response = await reader.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = to.Id });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(from.Id, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ChangeRole_ToTheRoleTheyHave_ChangesNothing()
    {
        var role = await SeedRoleAsync($"Same {NewMarker()}");
        var target = await SeedUserAsync(role.Id);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = role.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(role.Id, await RoleOfAsync(target.Id));
    }

    [Fact]
    public async Task ARoleGivenAway_CanThenBeDeleted()
    {
        var from = await SeedRoleAsync($"Leaving {NewMarker()}");
        var to = await SeedRoleAsync($"To {NewMarker()}");
        var target = await SeedUserAsync(from.Id);
        var admin = await _factory.CreateSystemAdminClientAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/admin/roles/{from.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/users/{target.Id}/role", new { roleId = to.Id })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/admin/roles/{from.Id}")).StatusCode);
    }

    [Fact]
    public async Task List_FiltersByRole_LeavingOutDeletedAdmins()
    {
        var role = await SeedRoleAsync($"Filtered {NewMarker()}");
        var active = await SeedUserAsync(role.Id);
        var invited = await SeedUserAsync(role.Id, AuthStatus.Invited);
        await SeedUserAsync(role.Id, AuthStatus.Deleted);
        await SeedUserAsync((await SeedRoleAsync($"Elsewhere {NewMarker()}")).Id);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/users/list", new { filters = new { roleId = role.Id } });
        using var withStatus = await admin.PostAsJsonAsync("/api/admin/users/list", new { filters = new { roleId = role.Id.ToString(), status = "Invited" } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal(2, data.GetProperty("totalItems").GetInt32());
        Assert.Equal(new[] { active.Id, invited.Id }.Order(), data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).Order());

        var filtered = (await withStatus.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(invited.Id, Assert.Single(filtered).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_WithAnUnreadableRoleId_FindsNobody()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/users/list", new { filters = new { roleId = "not-a-guid" } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await response.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("totalItems").GetInt32());
    }

    private static string NewMarker() => $"t09e{Guid.NewGuid():N}"[..16];

    private static async Task<JsonElement> AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var error = body.RootElement.GetProperty("errors")[0].Clone();
        Assert.Equal(message, error.GetProperty("message").GetString());
        return error;
    }

    private async Task<Role> SeedRoleAsync(string name, params string[] permissions)
    {
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = name, Code = NewMarker() };
        role.RolePermissions = permissions
            .Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionName = permission })
            .ToList();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Roles.Add(role);
        await context.SaveChangesAsync();
        return role;
    }

    private async Task<User> SeedUserAsync(Guid roleId, AuthStatus status = AuthStatus.Active)
    {
        var email = $"role.{Guid.NewGuid():N}@tests.local";
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Email = email,
            UserName = email,
            FirstName = "Role",
            LastName = "Changer",
            PasswordHash = PasswordHasher.Hash(Password),
            AuthStatus = status,
            RoleId = roleId
        };
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<HttpClient> ClientWithPermissionsAsync(params string[] permissions)
    {
        var role = await SeedRoleAsync($"Caller {NewMarker()}", permissions);
        return await SignedInAsync((await SeedUserAsync(role.Id)).Email);
    }

    private async Task<HttpClient> SignedInAsync(string email)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, Password));
        return client;
    }

    private async Task<Guid?> RoleOfAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId)
            .Select(user => user.RoleId)
            .SingleAsync();
    }
}
