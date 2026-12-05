using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Billing.IntegrationTests.Infrastructure;

public static class ApiClientExtensions
{
    /// <summary>Logs in with the given credentials through the admin login and returns the bearer token.</summary>
    public static async Task<string> LoginAsync(this HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/admin/login", new { email, password });
        response.EnsureSuccessStatusCode();

        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login response had no token.");
    }

    /// <summary>Logs in as the seeded system admin and returns a client that sends that token on every request.</summary>
    public static async Task<HttpClient> CreateSystemAdminClientAsync(this BillingApiFactory factory)
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<JsonDocument> ReadJsonAsync(this HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync());
}
