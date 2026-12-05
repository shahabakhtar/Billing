using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.Seeders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Billing.IntegrationTests.Auth;

/// <summary>
/// A token is accepted only when it is signed with our key AND names our issuer and audience.
/// Each forged token below is also registered as a login session, so the only thing that can reject it is the
/// issuer/audience check (sessions are otherwise valid).
/// </summary>
[Collection(ApiCollection.Name)]
public class TokenValidationTests
{
    private readonly BillingApiFactory _factory;

    public TokenValidationTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LoginToken_NamesTheConfiguredIssuerAndAudience()
    {
        var token = await _factory.CreateClient().LoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(TestSettings.JwtIssuer, jwt.Issuer);
        Assert.Contains(TestSettings.JwtAudience, jwt.Audiences);
    }

    [Fact]
    public async Task Token_WithTheRightIssuerAndAudience_IsAccepted()
    {
        var token = await RegisterSessionAsync(Mint(TestSettings.JwtIssuer, TestSettings.JwtAudience));

        var response = await GetMeAsync(token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Token_WithAWrongIssuer_IsRejected()
    {
        var token = await RegisterSessionAsync(Mint("Some.Other.Service", TestSettings.JwtAudience));

        var response = await GetMeAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_WithAWrongAudience_IsRejected()
    {
        var token = await RegisterSessionAsync(Mint(TestSettings.JwtIssuer, "Some.Other.Audience"));

        var response = await GetMeAsync(token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_RejectsATokenWithAWrongIssuer()
    {
        var token = await RegisterSessionAsync(Mint("Some.Other.Service", TestSettings.JwtAudience));
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/auth/logout", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DebugTenantHeader_NoLongerBypassesLogin_EvenInDevelopment()
    {
        await using var development = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        var client = development.CreateClient();
        client.DefaultRequestHeaders.Add("X-Debug-TenantId", Guid.NewGuid().ToString());

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Mint(string issuer, string audience)
    {
        var handler = new JwtSecurityTokenHandler();
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", SystemUserSeeder.SystemUserId.ToString())]),
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.ASCII.GetBytes(TestSettings.JwtKey)),
                SecurityAlgorithms.HmacSha256Signature)
        };
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    /// <summary>Stores the token as an active login session for the seeded admin, exactly as a real login would.</summary>
    private async Task<string> RegisterSessionAsync(string token)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        context.UserLoginTokens.Add(new UserLoginToken
        {
            Id = Guid.NewGuid(),
            UserId = SystemUserSeeder.SystemUserId,
            TenantId = Guid.Empty,
            LoginAccessToken = token,
            Interface = InterfaceType.Web,
            ExpiryInDays = 1,
            CreatedAt = now,
            ExpiresAt = now.AddDays(1)
        });
        await context.SaveChangesAsync();
        return token;
    }

    private async Task<HttpResponseMessage> GetMeAsync(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync("/api/me");
    }
}
