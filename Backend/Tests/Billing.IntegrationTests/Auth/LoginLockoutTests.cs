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

namespace Billing.IntegrationTests.Auth;

/// <summary>T09d: five wrong passwords in a row lock an account until an admin unlocks it.</summary>
[Collection(ApiCollection.Name)]
public class LoginLockoutTests
{
    private const string Password = "Tests-Password-1";
    private const string WrongPassword = "Not-The-Password-1";

    private readonly BillingApiFactory _factory;

    public LoginLockoutTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task FourWrongPasswords_StayOnSignIn_AndTheFifthLocksTheAccount()
    {
        var user = await CreateUserAsync();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            using var response = await LoginAsync(user.Email, WrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Email or password didn't match.", (await FirstErrorAsync(response)).GetProperty("message").GetString());
        }

        using var fifth = await LoginAsync(user.Email, WrongPassword);

        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);
        var error = await FirstErrorAsync(fifth);
        Assert.Equal("AccountLocked", error.GetProperty("type").GetString());
        Assert.Equal("TooManyAttempts", error.GetProperty("key").GetString());

        var saved = await ReloadAsync(user.Id);
        Assert.Equal(AuthStatus.Locked, saved.AuthStatus);
        Assert.Equal(LockReason.TooManyAttempts, saved.LockReason);
        Assert.NotNull(saved.LockedAt);
        Assert.Equal(5, saved.FailedLoginCount);
    }

    [Fact]
    public async Task ALockedAccount_IsRefused_EvenWithTheRightPassword()
    {
        var user = await CreateUserAsync();
        await FailAsync(user.Email, 5);

        using var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
        Assert.Equal("TooManyAttempts", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task AnAccountLockedByAnAdmin_ReportsThatReason()
    {
        var user = await CreateUserAsync(configure: entity =>
        {
            entity.AuthStatus = AuthStatus.Locked;
            entity.LockReason = LockReason.LockedByAdmin;
            entity.LockedAt = DateTime.UtcNow;
        });

        using var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
        Assert.Equal("LockedByAdmin", (await FirstErrorAsync(response)).GetProperty("key").GetString());
    }

    [Fact]
    public async Task ASuccessfulSignIn_StartsTheCountAgain()
    {
        var user = await CreateUserAsync();
        await FailAsync(user.Email, 4);

        using (var success = await LoginAsync(user.Email, Password))
            Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(0, (await ReloadAsync(user.Id)).FailedLoginCount);

        await FailAsync(user.Email, 4);

        var saved = await ReloadAsync(user.Id);
        Assert.Equal(AuthStatus.Active, saved.AuthStatus);
        Assert.Equal(4, saved.FailedLoginCount);
    }

    [Fact]
    public async Task ASuperAdmin_IsNeverLocked()
    {
        var user = await CreateUserAsync(configure: entity => entity.IsSuper = true);

        await FailAsync(user.Email, 7);

        var saved = await ReloadAsync(user.Id);
        Assert.Equal(AuthStatus.Active, saved.AuthStatus);
        Assert.Equal(0, saved.FailedLoginCount);
        using var response = await LoginAsync(user.Email, Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AnAdminWithASuperRole_IsNeverLocked()
    {
        var user = await CreateUserAsync(configure: entity => entity.RoleId = Roles.SystemOwnerId);

        await FailAsync(user.Email, 6);

        Assert.Equal(AuthStatus.Active, (await ReloadAsync(user.Id)).AuthStatus);
    }

    [Fact]
    public async Task WrongPasswordsForAnInvitedAccount_DoNotCount()
    {
        var user = await CreateUserAsync(configure: entity => entity.AuthStatus = AuthStatus.Invited);

        await FailAsync(user.Email, 6);

        var saved = await ReloadAsync(user.Id);
        Assert.Equal(AuthStatus.Invited, saved.AuthStatus);
        Assert.Equal(0, saved.FailedLoginCount);
    }

    [Fact]
    public async Task LockingTheAccount_EndsItsOpenSessions()
    {
        var user = await CreateUserAsync();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await client.LoginAsync(user.Email, Password));
        using (var before = await client.GetAsync("/api/me"))
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        await FailAsync(user.Email, 5);

        using var after = await client.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task WrongPasswordsSentAtTheSameTime_AreAllCounted_AndLockExactlyOnce()
    {
        var user = await CreateUserAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => LoginAsync(user.Email, WrongPassword)));

        try
        {
            var saved = await ReloadAsync(user.Id);
            Assert.Equal(AuthStatus.Locked, saved.AuthStatus);
            Assert.Equal(5, saved.FailedLoginCount);
            Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Locked);
            Assert.All(responses, response =>
                Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Locked }));
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }
    }

    private async Task FailAsync(string email, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            using var response = await LoginAsync(email, WrongPassword);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        }
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/system/login", new { email, password });

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }

    private async Task<User> CreateUserAsync(Action<User>? configure = null)
    {
        var marker = $"t09d{Guid.NewGuid():N}"[..16];
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = Portal.System,
            Email = $"lockout.{marker}@tests.local",
            UserName = $"lockout.{marker}@tests.local",
            FirstName = "Lockout",
            LastName = "Tester",
            PasswordHash = PasswordHasher.Hash(Password),
            AuthStatus = AuthStatus.Active,
            EmailConfirmed = true
        };
        configure?.Invoke(user);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<User> ReloadAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Users.AsNoTracking().IgnoreQueryFilters().SingleAsync(user => user.Id == id);
    }
}
