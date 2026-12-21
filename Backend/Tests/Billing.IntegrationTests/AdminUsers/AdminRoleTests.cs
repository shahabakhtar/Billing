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
public class AdminRoleTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminRoleTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Lookup_PagesAndSearchesTheAdminRoles()
    {
        var marker = NewMarker();
        await SeedRoleAsync($"Support {marker}", "Answers customers");
        await SeedRoleAsync($"Finance {marker}", "Sends invoices");
        await SeedRoleAsync($"Sales {marker}");
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles/lookup", new { searchTerm = marker, pageNumber = 1, pageSize = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal(3, data.GetProperty("totalItems").GetInt32());
        var items = data.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([$"Finance {marker}", $"Sales {marker}"], items.Select(item => item.GetProperty("name").GetString()!).ToArray());
        Assert.Equal("Sends invoices", items[0].GetProperty("description").GetString());
        Assert.Equal(["id", "name", "description", "isSuper"], items[0].EnumerateObject().Select(property => property.Name).ToArray());

        using var byDescription = await admin.PostAsJsonAsync("/api/admin/roles/lookup", new { searchTerm = "answers CUSTOMERS" });
        var found = (await byDescription.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("items").EnumerateArray();
        Assert.Contains(found, item => item.GetProperty("name").GetString() == $"Support {marker}");
    }

    [Fact]
    public async Task Lookup_MarksTheOwnerRoleSuper_AndLeavesOutOtherPortals()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles/lookup", new { searchTerm = "owner", pageSize = 100 });

        var items = (await response.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        var owner = Assert.Single(items, item => item.GetProperty("id").GetGuid() == Roles.SystemOwnerId);
        Assert.True(owner.GetProperty("isSuper").GetBoolean());
        Assert.DoesNotContain(items, item => item.GetProperty("id").GetGuid() == Roles.ServiceOwnerId);
    }

    [Theory]
    [InlineData(Permissions.RolesRead)]
    [InlineData(Permissions.UsersRead)]
    [InlineData(Permissions.UsersCreate)]
    [InlineData(Permissions.UsersUpdate)]
    public async Task Lookup_IsOpenToAnyoneWhoSeesARoleDropdown(string permission)
    {
        var client = await ClientWithPermissionsAsync(permission);

        using var response = await client.PostAsJsonAsync("/api/admin/roles/lookup", new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Lookup_NeedsAPermission()
    {
        var client = await ClientWithPermissionsAsync(Permissions.PlansRead);

        using var response = await client.PostAsJsonAsync("/api/admin/roles/lookup", new { });
        using var anonymous = await _factory.CreateClient().PostAsJsonAsync("/api/admin/roles/lookup", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task List_CountsUsersAndPermissions_LeavingOutDeletedAdmins()
    {
        var marker = NewMarker();
        var role = await SeedRoleAsync($"Counted {marker}", permissions: [Permissions.UsersRead, Permissions.UsersCreate]);
        await SeedUserAsync(role.Id);
        await SeedUserAsync(role.Id, AuthStatus.Locked);
        await SeedUserAsync(role.Id, AuthStatus.Deleted);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles/list", new { searchTerm = marker });

        var item = Assert.Single((await response.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("items").EnumerateArray());
        Assert.Equal(2, item.GetProperty("userCount").GetInt32());
        Assert.Equal(2, item.GetProperty("permissionCount").GetInt32());
    }

    [Fact]
    public async Task Get_ReturnsThePermissions_And404ForOtherPortals()
    {
        var role = await SeedRoleAsync($"Detail {NewMarker()}", permissions: [Permissions.PlansRead, Permissions.PlansCreate]);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync($"/api/admin/roles/{role.Id}");
        using var other = await admin.GetAsync($"/api/admin/roles/{Roles.ServiceOwnerId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal([Permissions.PlansCreate, Permissions.PlansRead],
            data.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Fact]
    public async Task Permissions_AreGroupedByPage_WithTheirParents()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.GetAsync("/api/admin/permissions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var groups = (await response.ReadJsonAsync()).RootElement.GetProperty("data").EnumerateArray().ToList();
        var roles = Assert.Single(groups, group => group.GetProperty("groupName").GetString() == "Roles");
        var permissions = roles.GetProperty("permissions").EnumerateArray().ToList();
        Assert.Equal(["Read", "Create", "Update", "Delete"], permissions.Select(permission => permission.GetProperty("shortName").GetString()!).ToArray());
        Assert.False(permissions[0].TryGetProperty("parentName", out _));
        Assert.Equal(Permissions.RolesRead, permissions[1].GetProperty("parentName").GetString());
    }

    [Fact]
    public async Task TheOwnerRole_HasTheRolePermissions()
    {
        using var scope = _factory.Services.CreateScope();
        var names = await scope.ServiceProvider.GetRequiredService<AppDbContext>().RolePermissions
            .IgnoreQueryFilters()
            .Where(permission => permission.RoleId == Roles.SystemOwnerId)
            .Select(permission => permission.PermissionName)
            .ToListAsync();

        Assert.Contains(Permissions.RolesRead, names);
        Assert.Contains(Permissions.RolesCreate, names);
        Assert.Contains(Permissions.RolesUpdate, names);
        Assert.Contains(Permissions.RolesDelete, names);
    }

    [Fact]
    public async Task Create_SavesTheRole_AndItsHoldersGetThePermissions()
    {
        var name = $"Support {NewMarker()}";
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles", new
        {
            name = $"  {name} ",
            description = " Answers customers ",
            permissions = new[] { Permissions.UsersRead, Permissions.UsersCreate, Permissions.UsersRead }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal(name, data.GetProperty("name").GetString());
        Assert.Equal("Answers customers", data.GetProperty("description").GetString());
        Assert.False(data.GetProperty("isSuper").GetBoolean());
        Assert.Equal(0, data.GetProperty("userCount").GetInt32());

        var roleId = data.GetProperty("id").GetGuid();
        var saved = await FindRoleAsync(roleId);
        Assert.Equal(Portal.System, saved.Portal);
        Assert.Equal("/admin", saved.DefaultLoginPage);
        Assert.Equal([Permissions.UsersCreate, Permissions.UsersRead], saved.RolePermissions.Select(permission => permission.PermissionName).Order().ToArray());

        var holder = await SignedInAsync((await SeedUserAsync(roleId)).Email);
        Assert.Equal(HttpStatusCode.OK, (await holder.PostAsJsonAsync("/api/admin/users/list", new { })).StatusCode);
    }

    [Fact]
    public async Task Create_WithATakenName_IsRefused_IgnoringCase()
    {
        var name = $"Support {NewMarker()}";
        await SeedRoleAsync(name);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles", new { name = name.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("Name", error.GetProperty("key").GetString());
        Assert.Equal($"There's already a role named {name.ToUpperInvariant()}. Choose another name.", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_ParallelWithTheSameName_SavesOnlyOne()
    {
        var name = $"Racing {NewMarker()}";
        var admin = await _factory.CreateSystemAdminClientAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.PostAsJsonAsync("/api/admin/roles", new { name })));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
    }

    [Theory]
    [InlineData(Permissions.UsersCreate, "Create Users needs Read Users. Add Read Users too.")]
    [InlineData("not_a_permission", "Choose permissions from the list.")]
    public async Task Create_WithBadPermissions_IsRefused(string permission, string message)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles", new { name = $"Bad {NewMarker()}", permissions = new[] { permission } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("Permissions", error.GetProperty("key").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("", "Enter a role name.")]
    [InlineData("   ", "Enter a role name.")]
    public async Task Create_WithoutAName_IsRefused(string name, string message)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/roles", new { name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Update_RenamesAndReplacesThePermissions_ForTheNextRequest()
    {
        var role = await SeedRoleAsync($"Editable {NewMarker()}", permissions: [Permissions.UsersRead, Permissions.PlansRead]);
        var holder = await SignedInAsync((await SeedUserAsync(role.Id)).Email);
        Assert.Equal(HttpStatusCode.OK, (await holder.PostAsJsonAsync("/api/admin/users/list", new { })).StatusCode);
        var admin = await _factory.CreateSystemAdminClientAsync();
        var newName = $"Renamed {NewMarker()}";

        using var response = await admin.PutAsJsonAsync($"/api/admin/roles/{role.Id}", new
        {
            name = newName,
            description = "New description",
            permissions = new[] { Permissions.PlansRead, Permissions.PlansCreate }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await FindRoleAsync(role.Id);
        Assert.Equal(newName, saved.Name);
        Assert.Equal("New description", saved.Description);
        Assert.Equal([Permissions.PlansCreate, Permissions.PlansRead], saved.RolePermissions.Select(permission => permission.PermissionName).Order().ToArray());
        // Still signed in, but the removed permission no longer works.
        Assert.Equal(HttpStatusCode.Forbidden, (await holder.PostAsJsonAsync("/api/admin/users/list", new { })).StatusCode);
    }

    [Fact]
    public async Task Update_KeepingTheSameName_IsAllowed()
    {
        var role = await SeedRoleAsync($"Same {NewMarker()}");
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/roles/{role.Id}", new { name = role.Name.ToLowerInvariant() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_ToAnotherRolesName_IsRefused()
    {
        var taken = await SeedRoleAsync($"Taken {NewMarker()}");
        var role = await SeedRoleAsync($"Mine {NewMarker()}");
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PutAsJsonAsync($"/api/admin/roles/{role.Id}", new { name = taken.Name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Name", (await FirstErrorAsync(response)).GetProperty("key").GetString());
        Assert.Equal(role.Name, (await FindRoleAsync(role.Id)).Name);
    }

    [Fact]
    public async Task TheOwnerRole_CanBeNeitherEditedNorDeleted()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var update = await admin.PutAsJsonAsync($"/api/admin/roles/{Roles.SystemOwnerId}", new { name = "Owner" });
        using var delete = await admin.DeleteAsync($"/api/admin/roles/{Roles.SystemOwnerId}");

        await AssertRefusedAsync(update, "The Owner role has every permission and can't be edited.");
        await AssertRefusedAsync(delete, "The Owner role can't be deleted.");
    }

    [Fact]
    public async Task YourOwnRole_CanBeNeitherEditedNorDeleted()
    {
        var role = await SeedRoleAsync($"Own {NewMarker()}", permissions: [Permissions.RolesRead, Permissions.RolesUpdate, Permissions.RolesDelete]);
        var client = await SignedInAsync((await SeedUserAsync(role.Id)).Email);

        using var update = await client.PutAsJsonAsync($"/api/admin/roles/{role.Id}", new { name = role.Name, permissions = new[] { Permissions.RolesRead } });
        using var delete = await client.DeleteAsync($"/api/admin/roles/{role.Id}");

        await AssertRefusedAsync(update, "You can't edit your own role. Ask another admin to change it.");
        await AssertRefusedAsync(delete, "You can't delete your own role.");
        Assert.Equal(3, (await FindRoleAsync(role.Id)).RolePermissions.Count);
    }

    [Fact]
    public async Task Delete_RemovesAnUnusedRole_AndUnlinksDeletedAdmins()
    {
        var role = await SeedRoleAsync($"Unused {NewMarker()}", permissions: [Permissions.UsersRead]);
        var deleted = await SeedUserAsync(role.Id, AuthStatus.Deleted);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/roles/{role.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await context.Roles.IgnoreQueryFilters().AnyAsync(entity => entity.Id == role.Id));
        Assert.False(await context.RolePermissions.IgnoreQueryFilters().AnyAsync(permission => permission.RoleId == role.Id));
        Assert.Null((await context.Users.IgnoreQueryFilters().SingleAsync(user => user.Id == deleted.Id)).RoleId);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/roles/{role.Id}")).StatusCode);
    }

    [Theory]
    [InlineData(1, "1 admin still has the {name} role. Give them another role first.")]
    [InlineData(2, "2 admins still have the {name} role. Give them another role first.")]
    public async Task Delete_OfARoleThatStillHasAdmins_IsRefused(int users, string message)
    {
        var role = await SeedRoleAsync($"Used {NewMarker()}");
        for (var index = 0; index < users; index++)
            await SeedUserAsync(role.Id, index == 0 ? AuthStatus.Invited : AuthStatus.Locked);
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.DeleteAsync($"/api/admin/roles/{role.Id}");

        await AssertRefusedAsync(response, message.Replace("{name}", role.Name));
        Assert.Equal(role.Name, (await FindRoleAsync(role.Id)).Name);
    }

    [Fact]
    public async Task WritingRoles_NeedsTheMatchingPermission()
    {
        var role = await SeedRoleAsync($"Target {NewMarker()}");
        var reader = await ClientWithPermissionsAsync(Permissions.RolesRead);

        using var create = await reader.PostAsJsonAsync("/api/admin/roles", new { name = $"New {NewMarker()}" });
        using var update = await reader.PutAsJsonAsync($"/api/admin/roles/{role.Id}", new { name = role.Name });
        using var delete = await reader.DeleteAsync($"/api/admin/roles/{role.Id}");
        using var list = await (await ClientWithPermissionsAsync(Permissions.UsersRead)).PostAsJsonAsync("/api/admin/roles/list", new { });

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task UpdateAndDelete_Return404_ForUnknownOrOtherPortalRoles()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var update = await admin.PutAsJsonAsync($"/api/admin/roles/{Roles.ServiceOwnerId}", new { name = "Owner" });
        using var delete = await admin.DeleteAsync($"/api/admin/roles/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    private static string NewMarker() => $"t09c{Guid.NewGuid():N}"[..16];

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await FirstErrorAsync(response)).GetProperty("message").GetString());
    }

    private async Task<Role> SeedRoleAsync(string name, string description = "", params string[] permissions)
    {
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = name, Code = NewMarker(), Description = description };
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
            LastName = "Tester",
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
        var role = await SeedRoleAsync($"Caller {NewMarker()}", permissions: permissions);
        return await SignedInAsync((await SeedUserAsync(role.Id)).Email);
    }

    private async Task<HttpClient> SignedInAsync(string email)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, Password));
        return client;
    }

    private async Task<Role> FindRoleAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(role => role.RolePermissions)
            .SingleAsync(role => role.Id == id);
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
