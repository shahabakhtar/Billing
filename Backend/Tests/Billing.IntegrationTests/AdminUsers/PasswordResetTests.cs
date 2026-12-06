using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Billing.Application.Common;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.IntegrationTests.AdminUsers;

[Collection(ApiCollection.Name)]
public class PasswordResetTests
{
    private const string Password = "Tests-Password-1";
    private const string NewPassword = "Teal-Harbour-42";
    private const string ResetSubject = "Reset your Billing admin password";
    private const string ChangedSubject = "Your Billing admin password was changed";
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(15);

    private readonly BillingApiFactory _factory;

    public PasswordResetTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ActiveAdmin_FollowsTheEmailedLink_ResetsThePassword_AndSignsIn()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var oldSession = await SignedInAsync(user.Email, Password);

        using var forgot = await ForgotAsync(user.Email);
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        var token = await TokenFromEmailAsync(user.Email);

        using var check = await GetAsync(token);
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        var owner = (await check.ReadJsonAsync()).RootElement.GetProperty("data");
        Assert.Equal("Reset", owner.GetProperty("firstName").GetString());
        Assert.Equal(user.Email, owner.GetProperty("email").GetString());
        Assert.True(owner.GetProperty("expiresAt").GetDateTime() < DateTime.UtcNow.AddMinutes(61));

        using var reset = await ResetAsync(token, NewPassword);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(user.Email, (await reset.ReadJsonAsync()).RootElement.GetProperty("data").GetProperty("email").GetString());

        Assert.False(await IsSignedInAsync(oldSession));
        Assert.False(string.IsNullOrEmpty(await _factory.CreateClient().LoginAsync(user.Email, NewPassword)));
        Assert.Contains(await EmailsToAsync(user.Email), email => email.Subject == ChangedSubject);
    }

    [Fact]
    public async Task Forgot_ForALockedAdmin_SendsTheLockedEmail_AndNoLink()
    {
        var user = await SeedAsync(AuthStatus.Locked);

        using var response = await ForgotAsync(user.Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.Equal("Your Billing admin account is locked", email.Subject);
        Assert.DoesNotContain("reset-password", email.HtmlBody);
        Assert.Empty(await TokensForAsync(user.Id));
    }

    [Fact]
    public async Task Forgot_ForAnInvitedAdmin_PointsThemToTheirInvitation()
    {
        var user = await SeedAsync(AuthStatus.Invited);

        using var response = await ForgotAsync(user.Email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.Equal("Finish setting up your Billing admin account", email.Subject);
        Assert.Empty(await TokensForAsync(user.Id));
    }

    [Theory]
    [InlineData(Portal.System, AuthStatus.Deleted)]
    [InlineData(Portal.ServicePortal, AuthStatus.Active)]
    public async Task Forgot_ForADeletedOrNonAdminUser_SendsNothing_AndAnswersTheSame(Portal portal, AuthStatus status)
    {
        var user = await SeedAsync(status, portal);

        using var response = await ForgotAsync(user.Email);
        using var unknown = await ForgotAsync($"nobody.{Guid.NewGuid():N}@tests.local");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(await response.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.Empty(await EmailsToAsync(user.Email));
        Assert.Empty(await TokensForAsync(user.Id));
    }

    [Fact]
    public async Task Forgot_SendsAtMostOneEmailAMinute_ToAnAddress()
    {
        var user = await SeedAsync(AuthStatus.Active);

        using var first = await ForgotAsync(user.Email);
        using var second = await ForgotAsync(user.Email);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await EmailsToAsync(user.Email));
        Assert.Single(await TokensForAsync(user.Id));

        await AgeEmailsAsync(user.Email, TimeSpan.FromSeconds(61));
        using var third = await ForgotAsync(user.Email);
        Assert.Equal(2, (await EmailsToAsync(user.Email)).Count);
    }

    [Fact]
    public async Task ANewerLink_ReplacesTheOlderOne()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var older = await AddResetTokenAsync(user.Id);
        await ForgotAsync(user.Email);
        var newer = LinkTokenFrom((await EmailsToAsync(user.Email)).Single().HtmlBody);

        await AssertLinkProblemAsync(await GetAsync(older), "Replaced");
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(newer)).StatusCode);
    }

    [Fact]
    public async Task Reset_UsesTheToken_SoTheLinkWorksOnce()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var token = await AddResetTokenAsync(user.Id);

        using var first = await ResetAsync(token, NewPassword);
        using var second = await ResetAsync(token, "Another-Password-9");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertLinkProblemAsync(second, "Used");
        Assert.True(PasswordHasher.Verify((await FindUserAsync(user.Id)).PasswordHash, NewPassword));
    }

    [Fact]
    public async Task ExpiredLink_IsRejected()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var token = await AddResetTokenAsync(user.Id, expiresAt: DateTime.UtcNow.AddMinutes(-1));

        await AssertLinkProblemAsync(await GetAsync(token), "Expired");
        await AssertLinkProblemAsync(await ResetAsync(token, NewPassword), "Expired");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-real-token")]
    public async Task UnknownOrMissingToken_IsInvalid(string token)
    {
        await AssertLinkProblemAsync(await GetAsync(token), "Invalid");
        await AssertLinkProblemAsync(await ResetAsync(token, NewPassword), "Invalid");
    }

    [Fact]
    public async Task AnInvitationLink_IsNotAResetLink()
    {
        var user = await SeedAsync(AuthStatus.Invited);
        var token = await AddResetTokenAsync(user.Id, UserActionTokenPurpose.Invitation);

        await AssertLinkProblemAsync(await GetAsync(token), "Invalid");
    }

    [Fact]
    public async Task Reset_OfALockedAccount_ChangesThePassword_ButKeepsItLocked()
    {
        var user = await SeedAsync(AuthStatus.Locked);
        var token = await AddResetTokenAsync(user.Id);

        using var reset = await ResetAsync(token, NewPassword);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var saved = await FindUserAsync(user.Id);
        Assert.Equal(AuthStatus.Locked, saved.AuthStatus);
        Assert.Equal(LockReason.TooManyAttempts, saved.LockReason);
        Assert.True(PasswordHasher.Verify(saved.PasswordHash, NewPassword));
        using var signIn = await _factory.CreateClient().PostAsJsonAsync("/api/auth/system/login", new { email = user.Email, password = NewPassword });
        Assert.Equal(HttpStatusCode.Locked, signIn.StatusCode);
    }

    [Fact]
    public async Task Reset_OfADeletedAccount_IsInvalid()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var token = await AddResetTokenAsync(user.Id);
        var admin = await _factory.CreateSystemAdminClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/admin/users/{user.Id}")).StatusCode);

        await AssertLinkProblemAsync(await ResetAsync(token, NewPassword), "Invalid");
    }

    [Theory]
    [InlineData("short1!", "Use at least 8 characters.")]
    [InlineData("password123", "This password is too common. Choose one that's harder to guess.")]
    [InlineData("{name}-2026!", "Don't use your email in your password.")]
    public async Task Reset_RejectsAWeakPassword_AndKeepsTheLinkOpen(string password, string message)
    {
        var user = await SeedAsync(AuthStatus.Active);
        var token = await AddResetTokenAsync(user.Id);

        using var response = await ResetAsync(token, password.Replace("{name}", user.Email.Split('@')[0]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal(message, error.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(token)).StatusCode);
        Assert.Empty(await EmailsToAsync(user.Email));
    }

    [Fact]
    public async Task ParallelResets_UseTheLinkOnce()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var token = await AddResetTokenAsync(user.Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(index => ResetAsync(token, $"{NewPassword}-{index}")));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Single(await EmailsToAsync(user.Email));
    }

    [Fact]
    public async Task ChangeOwn_KeepsThisSession_EndsTheOthers_AndSendsTheNotice()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var current = await SignedInAsync(user.Email, Password);
        var other = await SignedInAsync(user.Email, Password);

        using var response = await ChangeAsync(current, Password, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await IsSignedInAsync(current));
        Assert.False(await IsSignedInAsync(other));
        Assert.False(string.IsNullOrEmpty(await _factory.CreateClient().LoginAsync(user.Email, NewPassword)));
        var notice = Assert.Single(await EmailsToAsync(user.Email));
        Assert.Equal(ChangedSubject, notice.Subject);
        Assert.Contains($"{TestSettings.AdminPortalUrl}/forgot-password", notice.HtmlBody);
    }

    [Fact]
    public async Task ChangeOwn_WithAWrongCurrentPassword_IsRefused()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var client = await SignedInAsync(user.Email, Password);

        using var response = await ChangeAsync(client, "Wrong-Password-1", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("CurrentPassword", error.GetProperty("key").GetString());
        Assert.Equal("Your current password didn't match.", error.GetProperty("message").GetString());
        Assert.Equal(1, (await FindUserAsync(user.Id)).FailedLoginCount);
        Assert.Empty(await EmailsToAsync(user.Email));
    }

    [Fact]
    public async Task ChangeOwn_FifthWrongCurrentPassword_LocksTheAccount()
    {
        var user = await SeedAsync(AuthStatus.Active);
        var client = await SignedInAsync(user.Email, Password);
        await ResetFailedCountAsync(user.Id, LoginLockout.MaxFailedAttempts - 1);

        using var response = await ChangeAsync(client, "Wrong-Password-1", NewPassword);

        Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
        Assert.Equal("TooManyAttempts", (await FirstErrorAsync(response)).GetProperty("key").GetString());
        Assert.Equal(AuthStatus.Locked, (await FindUserAsync(user.Id)).AuthStatus);
        Assert.False(await IsSignedInAsync(client));
    }

    [Fact]
    public async Task ChangeOwn_ASuperAdmin_IsNeverLocked()
    {
        var user = await SeedAsync(AuthStatus.Active, roleId: Roles.SystemOwnerId);
        var client = await SignedInAsync(user.Email, Password);
        await ResetFailedCountAsync(user.Id, LoginLockout.MaxFailedAttempts - 1);

        using var response = await ChangeAsync(client, "Wrong-Password-1", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AuthStatus.Active, (await FindUserAsync(user.Id)).AuthStatus);
    }

    [Theory]
    [InlineData(Password, "Choose a password you aren't using now.")]
    [InlineData("password123", "This password is too common. Choose one that's harder to guess.")]
    public async Task ChangeOwn_RejectsABadNewPassword(string newPassword, string message)
    {
        var user = await SeedAsync(AuthStatus.Active);
        var client = await SignedInAsync(user.Email, Password);

        using var response = await ChangeAsync(client, Password, newPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal("NewPassword", error.GetProperty("key").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
        Assert.True(PasswordHasher.Verify((await FindUserAsync(user.Id)).PasswordHash, Password));
    }

    [Fact]
    public async Task ChangeOwn_NeedsSignIn()
    {
        using var response = await _factory.CreateClient().PostAsJsonAsync("/api/admin/account/password",
            new { currentPassword = Password, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/password/forgot", new { email });

    private Task<HttpResponseMessage> GetAsync(string token)
        => _factory.CreateClient().GetAsync($"/api/auth/password/reset?token={Uri.EscapeDataString(token)}");

    private Task<HttpResponseMessage> ResetAsync(string token, string password)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/password/reset", new { token, password });

    // A live session passes sign-in and may still lack the permission (403); an ended one gets 401.
    private static async Task<bool> IsSignedInAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/admin/users/list", new { });
        return response.StatusCode != HttpStatusCode.Unauthorized;
    }

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string currentPassword, string newPassword)
        => client.PostAsJsonAsync("/api/admin/account/password", new { currentPassword, newPassword });

    private static async Task AssertLinkProblemAsync(HttpResponseMessage response, string problem)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await FirstErrorAsync(response);
            Assert.Equal("ResetLink", error.GetProperty("type").GetString());
            Assert.Equal(problem, error.GetProperty("key").GetString());
        }
    }

    private async Task<User> SeedAsync(AuthStatus status, Portal portal = Portal.System, Guid? roleId = null, Action<User>? configure = null)
    {
        var email = $"reset.{Guid.NewGuid():N}@tests.local";
        var user = new User
        {
            Id = Guid.NewGuid(),
            Portal = portal,
            Email = email,
            UserName = email,
            FirstName = "Reset",
            LastName = "Tester",
            PasswordHash = status == AuthStatus.Invited ? string.Empty : PasswordHasher.Hash(Password),
            AuthStatus = status,
            RoleId = roleId
        };
        if (status == AuthStatus.Locked)
        {
            user.LockReason = LockReason.TooManyAttempts;
            user.LockedAt = DateTime.UtcNow;
        }
        configure?.Invoke(user);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<string> AddResetTokenAsync(Guid userId, UserActionTokenPurpose purpose = UserActionTokenPurpose.PasswordReset, DateTime? expiresAt = null)
    {
        var (entity, token) = ActionToken.New(userId, purpose, ActionToken.PasswordResetLifetime, createdBy: null);
        if (expiresAt != null)
            entity.ExpiresAt = expiresAt.Value;
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.UserActionTokens.Add(entity);
        await context.SaveChangesAsync();
        return token;
    }

    private async Task<HttpClient> SignedInAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await client.LoginAsync(email, password));
        return client;
    }

    // Signing in clears the count, so a test that needs one sets it after signing in.
    private async Task ResetFailedCountAsync(Guid userId, int count)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.FailedLoginCount, count));
    }

    private async Task AgeEmailsAsync(string email, TimeSpan age)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .Where(message => message.ToEmail == email)
            .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.CreatedAt, message => message.CreatedAt - age));
    }

    private async Task<string> TokenFromEmailAsync(string email)
    {
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(default);
        var received = await _factory.Mailpit.WaitForMessageToAsync(email, MailTimeout);
        Assert.NotNull(received);
        Assert.Equal(ResetSubject, received.Subject);
        return LinkTokenFrom(received.Html);
    }

    private static string LinkTokenFrom(string html)
    {
        var link = Regex.Match(html, @"/reset-password\?token=([A-Za-z0-9_-]+)");
        Assert.True(link.Success, "The email has a reset link.");
        return link.Groups[1].Value;
    }

    private async Task<List<EmailOutboxMessage>> EmailsToAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().EmailOutboxMessages
            .AsNoTracking()
            .Where(message => message.ToEmail == email)
            .OrderBy(message => message.CreatedAt)
            .ToListAsync();
    }

    private async Task<User> FindUserAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(user => user.Id == id);
    }

    private async Task<List<UserActionToken>> TokensForAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserActionTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(token => token.UserId == userId)
            .ToListAsync();
    }

    private static async Task<JsonElement> FirstErrorAsync(HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("errors")[0].Clone();
    }
}
