using System.Net;
using System.Net.Http.Json;
using Billing.IntegrationTests.Infrastructure;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Billing.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public class RateLimitingTests
{
    private readonly BillingApiFactory _factory;

    public RateLimitingTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SignIn_AboveTheLimit_IsRefused_ForThatAddressOnly()
    {
        using var api = _factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(settings =>
            settings.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:SignInPerMinute"] = "2" })));
        using var client = api.CreateClient();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await SignInAsync(client, "203.0.113.1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var refused = await SignInAsync(client, "203.0.113.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter);
        Assert.Contains(RateLimitingService.TooManyRequestsMessage, await refused.Content.ReadAsStringAsync());

        using var someoneElse = await SignInAsync(client, "203.0.113.2");
        Assert.Equal(HttpStatusCode.Unauthorized, someoneElse.StatusCode);

        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string ipAddress)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Headers.Add("X-Forwarded-For", ipAddress);
        request.Content = JsonContent.Create(new { email = "nobody@example.com", password = "Wrong-password-1" });
        return await client.SendAsync(request);
    }
}
