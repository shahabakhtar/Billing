using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class AdminUserListTests
{
    private const string Password = "Tests-Password-1";

    private readonly BillingApiFactory _factory;

    public AdminUserListTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task List_WithoutAToken_Returns401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/admin/users/list", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_WithoutReadUsersPermission_Returns403()
    {
        var marker = NewMarker();
        var role = new Role { Id = Guid.NewGuid(), Portal = Portal.System, Name = $"No permissions {marker}", Code = marker };
        var user = NewUser(marker, "noperm", Portal.System, AuthStatus.Active, role.Id);
        await SaveAsync(role, user);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await client.LoginAsync(user.Email, Password));

        var list = await client.PostAsJsonAsync("/api/admin/users/list", new { });
        var get = await client.GetAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
    }

    [Fact]
    public async Task List_ReturnsSystemUsersOnly_AndHidesDeletedUsers()
    {
        var marker = NewMarker();
        var active = NewUser(marker, "active", Portal.System, AuthStatus.Active);
        var invited = NewUser(marker, "invited", Portal.System, AuthStatus.Invited);
        var deleted = NewUser(marker, "deleted", Portal.System, AuthStatus.Deleted);
        var customer = NewUser(marker, "customer", Portal.ServicePortal, AuthStatus.Active);
        await SaveAsync(active, invited, deleted, customer);

        using var page = await ListAsync(new { searchTerm = marker, pageSize = 50 });

        var ids = Items(page).Select(item => item.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(2, page.RootElement.GetProperty("data").GetProperty("totalItems").GetInt32());
        Assert.Contains(active.Id, ids);
        Assert.Contains(invited.Id, ids);
        Assert.DoesNotContain(deleted.Id, ids);
        Assert.DoesNotContain(customer.Id, ids);
    }

    [Fact]
    public async Task List_NeverReturnsSecrets()
    {
        var marker = NewMarker();
        await SaveAsync(NewUser(marker, "secret", Portal.System, AuthStatus.Active));

        using var page = await ListAsync(new { searchTerm = marker });

        var item = Assert.Single(Items(page));
        var names = item.EnumerateObject().Select(property => property.Name).ToList();
        Assert.DoesNotContain(names, name => name.Contains("password", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, name => name.Contains("otp", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, name => name.Contains("invitation", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Active", item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task List_FiltersByStatus()
    {
        var marker = NewMarker();
        var invited = NewUser(marker, "invited", Portal.System, AuthStatus.Invited);
        await SaveAsync(invited, NewUser(marker, "active", Portal.System, AuthStatus.Active));

        using var page = await ListAsync(new { searchTerm = marker, filters = new { status = "Invited" } });

        var item = Assert.Single(Items(page));
        Assert.Equal(invited.Id, item.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_FiltersBySeveralStatuses()
    {
        var marker = NewMarker();
        var invited = NewUser(marker, "invited", Portal.System, AuthStatus.Invited);
        var locked = NewUser(marker, "locked", Portal.System, AuthStatus.Locked);
        await SaveAsync(invited, locked, NewUser(marker, "active", Portal.System, AuthStatus.Active));

        using var page = await ListAsync(new { searchTerm = marker, filters = new { status = new[] { "Invited", "Locked" } } });

        var ids = Items(page).Select(item => item.GetProperty("id").GetGuid()).ToHashSet();
        Assert.Equal(new HashSet<Guid> { invited.Id, locked.Id }, ids);
    }

    [Fact]
    public async Task List_AcceptsCommaSeparatedStatuses_AndDropsUnknownOnes()
    {
        var marker = NewMarker();
        var locked = NewUser(marker, "locked", Portal.System, AuthStatus.Locked);
        await SaveAsync(locked, NewUser(marker, "active", Portal.System, AuthStatus.Active));

        using var page = await ListAsync(new { searchTerm = marker, filters = new { status = "Locked, Bogus" } });

        Assert.Equal(locked.Id, Assert.Single(Items(page)).GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[\"Bogus\"]")]
    public async Task List_WithNoUsableStatus_DoesNotFilter(string statusJson)
    {
        var marker = NewMarker();
        await SaveAsync(
            NewUser(marker, "invited", Portal.System, AuthStatus.Invited),
            NewUser(marker, "active", Portal.System, AuthStatus.Active));

        using var page = await ListAsync(new
        {
            searchTerm = marker,
            filters = new Dictionary<string, object> { ["status"] = JsonDocument.Parse(statusJson).RootElement }
        });

        Assert.Equal(2, Items(page).Count());
    }

    [Fact]
    public async Task List_NeverReturnsDeletedAdmins_EvenWhenAskedFor()
    {
        var marker = NewMarker();
        var active = NewUser(marker, "active", Portal.System, AuthStatus.Active);
        await SaveAsync(active, NewUser(marker, "deleted", Portal.System, AuthStatus.Deleted));

        using var page = await ListAsync(new { searchTerm = marker, filters = new { status = new[] { "Deleted", "Active" } } });

        Assert.Equal(active.Id, Assert.Single(Items(page)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_PagesAndSorts()
    {
        var marker = NewMarker();
        var alpha = NewUser(marker, "a", Portal.System, AuthStatus.Active, firstName: "Alpha");
        var zulu = NewUser(marker, "z", Portal.System, AuthStatus.Active, firstName: "Zulu");
        await SaveAsync(zulu, alpha);

        using var first = await ListAsync(new { searchTerm = marker, pageSize = 1, pageNumber = 1, sortBy = "firstName", sortMode = "desc" });
        using var second = await ListAsync(new { searchTerm = marker, pageSize = 1, pageNumber = 2, sortBy = "firstName", sortMode = "desc" });

        var data = first.RootElement.GetProperty("data");
        Assert.Equal(2, data.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, data.GetProperty("totalPages").GetInt32());
        Assert.Equal(zulu.Id, Assert.Single(Items(first)).GetProperty("id").GetGuid());
        Assert.Equal(alpha.Id, Assert.Single(Items(second)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_IgnoresClientChosenColumns_SoSecretsCannotBeQueried()
    {
        var marker = NewMarker();
        await SaveAsync(NewUser(marker, "probe", Portal.System, AuthStatus.Active));

        // A caller tries to filter and search on the password hash; both are ignored.
        using var page = await ListAsync(new
        {
            searchTerm = marker,
            searchProps = new[] { "PasswordHash" },
            filters = new Dictionary<string, object> { ["passwordHash"] = "no-hash-contains-this", ["unknownColumn"] = "x" }
        });

        Assert.Single(Items(page));
    }

    [Fact]
    public async Task Get_ReturnsTheAdminUser_WithItsRole()
    {
        var marker = NewMarker();
        var user = NewUser(marker, "get", Portal.System, AuthStatus.Active, Roles.SystemOwnerId);
        await SaveAsync(user);
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.GetAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var data = body.RootElement.GetProperty("data");
        Assert.Equal(user.Email, data.GetProperty("email").GetString());
        Assert.Equal("Owner", data.GetProperty("roleName").GetString());
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active)]
    public async Task Get_Returns404_ForDeletedOrNonAdminUsers(Portal portal, AuthStatus status)
    {
        var user = NewUser(NewMarker(), "hidden", portal, status);
        await SaveAsync(user);
        var client = await _factory.CreateSystemAdminClientAsync();

        var response = await client.GetAsync($"/api/admin/users/{user.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static string NewMarker() => $"t04{Guid.NewGuid():N}"[..16];

    private static User NewUser(string marker, string name, Portal portal, AuthStatus status, Guid? roleId = null, string? firstName = null) => new()
    {
        Id = Guid.NewGuid(),
        Portal = portal,
        Email = $"{name}.{marker}@tests.local",
        UserName = $"{name}.{marker}@tests.local",
        FirstName = firstName ?? name,
        LastName = "Tester",
        PasswordHash = PasswordHasher.Hash(Password),
        AuthStatus = status,
        RoleId = roleId,
        EmailConfirmed = true
    };

    private async Task SaveAsync(params object[] entities)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private async Task<JsonDocument> ListAsync(object request)
    {
        var client = await _factory.CreateSystemAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/admin/users/list", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static List<JsonElement> Items(JsonDocument page)
        => page.RootElement.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
}
