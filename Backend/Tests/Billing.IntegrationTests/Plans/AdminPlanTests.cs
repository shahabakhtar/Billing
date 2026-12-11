using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.IntegrationTests.Invoices;
using Billing.IntegrationTests.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public class AdminPlanTests
{
    private readonly BillingApiFactory _factory;

    public AdminPlanTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_SavesADraft_WithVersionOne_AndACodeFromTheName()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();

        using var response = await admin.PostAsJsonAsync("/api/admin/plans", Save($"  Business {marker} ", trialDays: 14, isPublic: true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal($"BUSINESS-{marker.ToUpperInvariant()}", data.GetProperty("code").GetString());
        Assert.Equal($"Business {marker}", data.GetProperty("name").GetString());
        var version = data.GetProperty("currentVersion");
        Assert.Equal("Draft", version.GetProperty("status").GetString());
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal(14, version.GetProperty("trialDays").GetInt32());
        Assert.Empty(version.GetProperty("applications").EnumerateArray());
        Assert.Empty(version.GetProperty("prices").EnumerateArray());
        Assert.False(data.GetProperty("isActive").GetBoolean());
        Assert.True(data.GetProperty("isPublic").GetBoolean());
        Assert.False(data.GetProperty("hasSubscriptions").GetBoolean());
        Assert.Equal(0, data.GetProperty("currentSubscriptionCount").GetInt32());
    }

    [Fact]
    public async Task ASecondPlan_WithTheSameName_IgnoringCase_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Starter {Marker()}";
        await CreateAsync(admin, name);

        using var response = await admin.PostAsJsonAsync("/api/admin/plans", Save($" {name.ToUpperInvariant()} "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Name", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task NamesThatMakeTheSameCode_GetASuffix()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();

        var first = await CreateAsync(admin, $"Pro {marker}");
        var second = await CreateAsync(admin, $"Pro {marker}!");

        Assert.Equal($"PRO-{marker.ToUpperInvariant()}", await CodeAsync(admin, first));
        Assert.Equal($"PRO-{marker.ToUpperInvariant()}-2", await CodeAsync(admin, second));
    }

    [Fact]
    public async Task Update_SavesTheBasics_AndKeepsTheCodeWhenNoneIsTyped()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, $"Team {Marker()}");
        var code = await CodeAsync(admin, id);
        var marker = Marker();
        var newName = $"Team Plus {marker}";

        using var response = await admin.PutAsJsonAsync($"/api/admin/plans/{id}",
            Save(newName, "Yearly", trialDays: 30, isPublic: true, description: "For growing teams"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await DataAsync(response);
        Assert.Equal(newName, data.GetProperty("name").GetString());
        Assert.Equal(code, data.GetProperty("code").GetString());
        Assert.Equal("Yearly", data.GetProperty("interval").GetString());
        Assert.Equal(30, data.GetProperty("currentVersion").GetProperty("trialDays").GetInt32());
        Assert.Equal("For growing teams", data.GetProperty("description").GetString());
        Assert.False(data.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task ATypedCode_IsStoredInCapitals_AndATakenOneIsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        var code = $"custom-{marker}";

        var first = await CreateAsync(admin, $"Custom {marker}", code: $"  {code} ");
        using var second = await admin.PostAsJsonAsync("/api/admin/plans", Save($"Custom Two {marker}", code: code.ToUpperInvariant()));

        Assert.Equal(code.ToUpperInvariant(), await CodeAsync(admin, first));
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal("Code", (await FirstErrorAsync(second)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task TheInterval_IsLocked_OnceThePlanHasASubscription_ButOtherEditsSave()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        var planId = await PlanOfAsync(subscription);
        var name = $"Locked {Marker()}";
        var code = await CodeAsync(admin, planId);

        using var yearly = await admin.PutAsJsonAsync($"/api/admin/plans/{planId}", Save(name, "Yearly", code: code));
        using var monthly = await admin.PutAsJsonAsync($"/api/admin/plans/{planId}", Save(name, "Monthly", trialDays: 7, code: code));

        Assert.Equal(HttpStatusCode.BadRequest, yearly.StatusCode);
        Assert.Equal("Interval", (await FirstErrorAsync(yearly)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, monthly.StatusCode);
        var data = await DataAsync(monthly);
        Assert.Equal(name, data.GetProperty("name").GetString());
        Assert.Equal(code!.ToUpperInvariant(), data.GetProperty("code").GetString());
        Assert.True(data.GetProperty("hasSubscriptions").GetBoolean());
    }

    [Fact]
    public async Task TheCode_IsLocked_OnceThePlanHasASubscription()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        var planId = await PlanOfAsync(subscription);
        var code = await CodeAsync(admin, planId);
        var name = $"Renamed {Marker()}";

        using var changed = await admin.PutAsJsonAsync($"/api/admin/plans/{planId}", Save(name, code: $"Other-{Marker()}"));
        using var fromName = await admin.PutAsJsonAsync($"/api/admin/plans/{planId}", Save(name));

        Assert.Equal(HttpStatusCode.BadRequest, changed.StatusCode);
        Assert.Equal("Code", (await FirstErrorAsync(changed)).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.OK, fromName.StatusCode);
        Assert.Equal(code, await CodeAsync(admin, planId));
    }

    [Fact]
    public async Task Details_CountCurrentSubscriptions_ForTheSwitchOffWarning()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var subscription = await InvoiceStructureTests.SeedSubscriptionAsync(_factory);
        var planId = await PlanOfAsync(subscription);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var saved = await context.TenantSubscriptions.IgnoreQueryFilters().SingleAsync(entity => entity.Id == subscription.Id);
            saved.IsCurrent = true;
            await context.SaveChangesAsync();
        }

        using var response = await admin.GetAsync($"/api/admin/plans/{planId}");

        var data = await DataAsync(response);
        Assert.Equal(1, data.GetProperty("currentSubscriptionCount").GetInt32());
        Assert.True(data.GetProperty("hasSubscriptions").GetBoolean());
    }

    [Fact]
    public async Task ASaveFromAnOutOfDateCopy_IsRefused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, $"Shared {Marker()}");
        var loaded = await VersionAsync(admin, id);

        using var first = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Save($"Shared A {Marker()}", version: loaded));
        using var second = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Save($"Shared B {Marker()}", version: loaded));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal("RowVersion", (await FirstErrorAsync(second)).GetProperty("key").GetString());
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("Valid", 366)]
    [InlineData("Valid", -1)]
    public async Task InvalidBasics_AreRefused(string name, int trialDays)
    {
        var admin = await _factory.CreateSystemAdminClientAsync();

        using var response = await admin.PostAsJsonAsync("/api/admin/plans", Save(name == "Valid" ? $"Valid {Marker()}" : name, trialDays: trialDays));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SearchesAndFilters()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        var monthlyPublic = await CreateAsync(admin, $"List A {marker}", isPublic: true);
        var yearlyPrivate = await CreateAsync(admin, $"List B {marker}", interval: "Yearly");

        Assert.Equal([monthlyPublic, yearlyPrivate], await IdsAsync(admin, marker));
        Assert.Equal([yearlyPrivate], await IdsAsync(admin, marker, new { interval = "Yearly" }));
        Assert.Equal([monthlyPublic], await IdsAsync(admin, marker, new { isPublic = true }));
        Assert.Equal([monthlyPublic, yearlyPrivate], await IdsAsync(admin, marker, new { status = "Draft", isActive = false }));
        Assert.Empty(await IdsAsync(admin, marker, new { status = "Published" }));
        Assert.Equal([monthlyPublic, yearlyPrivate], await IdsAsync(admin, marker, new { interval = new[] { "Monthly", "Yearly" } }));
        Assert.Equal([monthlyPublic, yearlyPrivate], await IdsAsync(admin, marker, new { status = new[] { "Draft", "Published" } }));
        Assert.Equal([monthlyPublic, yearlyPrivate], await IdsAsync(admin, marker, new { sale = new[] { "NotOnSale" } }));
        Assert.Empty(await IdsAsync(admin, marker, new { sale = new[] { "Active", "Inactive" } }));
        Assert.Equal([yearlyPrivate, monthlyPublic], await IdsAsync(admin, marker, sortBy: "name", sortMode: "desc"));
    }

    [Fact]
    public async Task List_ShowsAPublishedPlanOnSale()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);
        using (var published = await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { }))
            published.EnsureSuccessStatusCode();

        Assert.Equal([plan.Id], await IdsAsync(admin, plan.Name, new { sale = new[] { "Active" }, status = new[] { "Published" } }));
        Assert.Empty(await IdsAsync(admin, plan.Name, new { sale = new[] { "Inactive", "NotOnSale" } }));

        using var response = await admin.PostAsJsonAsync("/api/admin/plans/list", new { searchTerm = plan.Name });
        var row = (await DataAsync(response)).GetProperty("items")[0];
        Assert.Equal(0, row.GetProperty("currentSubscriptionCount").GetInt32());
        Assert.Equal(["TimeLinks"], row.GetProperty("currentVersion").GetProperty("applicationNames").EnumerateArray().Select(name => name.GetString()));
    }

    [Fact]
    public async Task List_PagesTheResults()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        for (var index = 0; index < 3; index++)
            await CreateAsync(admin, $"Page {index} {marker}");

        using var response = await admin.PostAsJsonAsync("/api/admin/plans/list", new { searchTerm = marker, pageNumber = 2, pageSize = 2 });

        var data = await DataAsync(response);
        Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.Equal(3, data.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task NameTaken_AnswersWhileTyping()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var name = $"Typing {Marker()}";
        var id = await CreateAsync(admin, name);

        Assert.True(await TakenAsync(admin, $"  {name.ToLowerInvariant()} "));
        Assert.False(await TakenAsync(admin, name, exceptId: id));
        Assert.False(await TakenAsync(admin, $"Free {Marker()}"));
    }

    [Fact]
    public async Task CodeTaken_AnswersWhileTyping()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var marker = Marker();
        var id = await CreateAsync(admin, $"Code {marker}", code: $"typed-{marker}");

        Assert.True(await CodeTakenAsync(admin, $"  typed-{marker} "));
        Assert.False(await CodeTakenAsync(admin, $"typed-{marker}", exceptId: id));
        Assert.False(await CodeTakenAsync(admin, $"free-{Marker()}"));
        Assert.False(await CodeTakenAsync(admin, "   "));
    }

    [Fact]
    public async Task ADraft_CanBeDeleted_WithItsApplicationsAndPrices_AndItsNameReused()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);

        using var deleted = await admin.DeleteAsync($"/api/admin/plans/{plan.Id}");
        using var gone = await admin.GetAsync($"/api/admin/plans/{plan.Id}");
        using var again = await admin.PostAsJsonAsync("/api/admin/plans", Save(plan.Name));

        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task APublishedOrSubscribedPlan_CantBeDeleted()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var plan = await PlanPublishTests.CreateCompletePlanAsync(_factory, admin);
        using (var published = await admin.PostAsJsonAsync($"/api/admin/plans/{plan.Id}/publish", new { }))
            published.EnsureSuccessStatusCode();
        var subscribed = await PlanOfAsync(await InvoiceStructureTests.SeedSubscriptionAsync(_factory));

        using var publishedDelete = await admin.DeleteAsync($"/api/admin/plans/{plan.Id}");
        using var subscribedDelete = await admin.DeleteAsync($"/api/admin/plans/{subscribed}");
        using var stillThere = await admin.GetAsync($"/api/admin/plans/{plan.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, publishedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, subscribedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }

    [Fact]
    public async Task DeletingADraft_NeedsTheDeletePermission_AndAnUpToDateCopy()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, $"To delete {Marker()}");
        var editor = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead, Permissions.PlansUpdate);
        var stale = await VersionAsync(admin, id);
        using (var changed = await admin.PutAsJsonAsync($"/api/admin/plans/{id}", Save($"Changed {Marker()}")))
            changed.EnsureSuccessStatusCode();

        using var editorDelete = await editor.DeleteAsync($"/api/admin/plans/{id}");
        using var staleDelete = await admin.DeleteAsync($"/api/admin/plans/{id}?rowVersion={stale}");

        Assert.Equal(HttpStatusCode.Forbidden, editorDelete.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, staleDelete.StatusCode);
    }

    [Fact]
    public async Task EachEndpoint_NeedsItsPermission()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var id = await CreateAsync(admin, $"Guarded {Marker()}");
        var reader = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.PlansRead);
        var nobody = await AdminRegionTests.ClientWithPermissionsAsync(_factory, Permissions.RegionsRead);

        using var readerList = await reader.PostAsJsonAsync("/api/admin/plans/list", new { });
        using var readerGet = await reader.GetAsync($"/api/admin/plans/{id}");
        using var readerCreate = await reader.PostAsJsonAsync("/api/admin/plans", Save($"Nope {Marker()}"));
        using var readerUpdate = await reader.PutAsJsonAsync($"/api/admin/plans/{id}", Save($"Nope {Marker()}"));
        using var readerNameTaken = await reader.GetAsync("/api/admin/plans/name-taken?name=x");
        using var readerCodeTaken = await reader.GetAsync("/api/admin/plans/code-taken?code=x");
        using var nobodyList = await nobody.PostAsJsonAsync("/api/admin/plans/list", new { });

        Assert.Equal(HttpStatusCode.OK, readerList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readerGet.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerNameTaken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readerCodeTaken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, nobodyList.StatusCode);
    }

    private static object Save(
        string name, string interval = "Monthly", int trialDays = 0, bool isPublic = false, string? description = null, uint? version = null, string? code = null)
        => new { name, description, interval, isPublic, rowVersion = version, code, currentVersion = new { trialDays, seatBillingModel = "PerSeat" } };

    private static async Task<Guid> CreateAsync(HttpClient admin, string name, string interval = "Monthly", bool isPublic = false, string? code = null)
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/plans", Save(name, interval, isPublic: isPublic, code: code));
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<string?> CodeAsync(HttpClient admin, Guid id)
    {
        using var response = await admin.GetAsync($"/api/admin/plans/{id}");
        return (await DataAsync(response)).GetProperty("code").GetString();
    }

    private static async Task<uint> VersionAsync(HttpClient admin, Guid id)
    {
        using var response = await admin.GetAsync($"/api/admin/plans/{id}");
        return (await DataAsync(response)).GetProperty("rowVersion").GetUInt32();
    }

    private static async Task<Guid[]> IdsAsync(
        HttpClient admin, string searchTerm, object? filters = null, string? sortBy = null, string sortMode = "asc")
    {
        using var response = await admin.PostAsJsonAsync("/api/admin/plans/list", new { searchTerm, filters, sortBy, sortMode, pageSize = 100 });
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ToArray();
    }

    private static async Task<bool> TakenAsync(HttpClient admin, string name, Guid? exceptId = null)
    {
        var query = $"/api/admin/plans/name-taken?name={Uri.EscapeDataString(name)}" + (exceptId == null ? "" : $"&exceptId={exceptId}");
        using var response = await admin.GetAsync(query);
        return (await DataAsync(response)).GetProperty("taken").GetBoolean();
    }

    private static async Task<bool> CodeTakenAsync(HttpClient admin, string code, Guid? exceptId = null)
    {
        var query = $"/api/admin/plans/code-taken?code={Uri.EscapeDataString(code)}" + (exceptId == null ? "" : $"&exceptId={exceptId}");
        using var response = await admin.GetAsync(query);
        response.EnsureSuccessStatusCode();
        return (await DataAsync(response)).GetProperty("taken").GetBoolean();
    }

    private async Task<Guid> PlanOfAsync(TenantSubscription subscription)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().BillingPlanVersions
            .Where(version => version.Id == subscription.BillingPlanVersionId)
            .Select(version => version.BillingPlanId)
            .SingleAsync();
    }

    private static string Marker() => Guid.NewGuid().ToString("N")[..10];

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").Clone();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
