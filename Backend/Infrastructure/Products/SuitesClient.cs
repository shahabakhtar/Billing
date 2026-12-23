using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Billing.Application.Abstractions;
using Billing.Application.Config;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Products;

public sealed class SuitesClient : ISuitesClient
{
    // Suites reads enums by name, as the subscription it fetches from billing.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _http;
    private readonly SuitesConfig _config;

    public SuitesClient(HttpClient http, IOptions<SuitesConfig> config)
    {
        _http = http;
        _config = config.Value;
    }

    public async Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
    {
        var path = $"/api/integrations/billing/organizations/{Uri.EscapeDataString(suitesOrganizationId)}/usage";
        var envelope = await SendAsync<Envelope<Usage>>(HttpMethod.Get, path, cancellationToken);
        if (envelope?.Data?.Features is not { Count: > 0 } features)
            throw new HttpRequestException("Suites answered without any usage.");
        return features.ToDictionary(feature => feature.FeatureCode, feature => feature.Used);
    }

    public async Task<SuitesOrganizationPage> GetOrganizationsAsync(string? search, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = $"?pageNumber={pageNumber}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(search))
            query += "&search=" + Uri.EscapeDataString(search.Trim());
        var envelope = await SendAsync<Envelope<OrganizationsPage>>(HttpMethod.Get, "/api/integrations/billing/organizations" + query, cancellationToken);
        if (envelope?.Data is not { } page)
            throw new HttpRequestException("Suites answered without a list of organizations.");
        return new SuitesOrganizationPage(page.Data ?? [], page.TotalItems, page.PageNumber, page.PageSize);
    }

    public async Task SyncAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
    {
        var path = $"/api/integrations/billing/organizations/{Uri.EscapeDataString(suitesOrganizationId)}/sync";
        await SendAsync<Envelope<object>>(HttpMethod.Post, path, cancellationToken);
    }

    public async Task<SuitesOrganizationCheck> CheckOrganizationAsync(string slug, string ownerEmail, CancellationToken cancellationToken = default)
    {
        var path = $"/api/integrations/billing/organizations/check?slug={Uri.EscapeDataString(slug)}&ownerEmail={Uri.EscapeDataString(ownerEmail)}";
        var envelope = await SendAsync<Envelope<SuitesOrganizationCheck>>(HttpMethod.Get, path, cancellationToken);
        return envelope?.Data ?? throw new HttpRequestException("Suites answered the check without a result.");
    }

    public async Task<SuitesCreatedOrganization> CreateOrganizationAsync(SuitesNewOrganization organization, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.Serialize(organization, Json);
        var envelope = await SendAsync<Envelope<SuitesCreatedOrganization>>(HttpMethod.Post, "/api/integrations/billing/organizations", cancellationToken, body);
        return envelope?.Data ?? throw new HttpRequestException("Suites answered without the organization it created.");
    }

    /// <summary>Company Suits computes the same value (BillingSignatureHelper); a change here must be made there too.</summary>
    public static string Sign(string secret, string timestamp, string method, string path, string body)
    {
        var payload = $"{timestamp}.{method}.{path}.{body}";
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    #region Private helpers

    // The path includes the query string: Suites signs both.
    // Suites signs the exact body it receives, so the body is sent as the same string that was signed.
    private async Task<T?> SendAsync<T>(HttpMethod method, string path, CancellationToken cancellationToken, string body = "")
    {
        if (string.IsNullOrWhiteSpace(_config.BaseUrl) || string.IsNullOrWhiteSpace(_config.SigningSecret))
            throw new InvalidOperationException("Products:Suites:BaseUrl and Products:Suites:SigningSecret are required to call Suites.");

        using var request = new HttpRequestMessage(method, _config.BaseUrl.TrimEnd('/') + path);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        request.Headers.Add("X-Timestamp", timestamp);
        request.Headers.Add("X-Signature", Sign(_config.SigningSecret, timestamp, method.Method, path, body));
        if (body.Length > 0)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports a timeout as a cancellation, which callers would take for the application shutting down.
            throw new TimeoutException("Suites did not answer in time.", exception);
        }
    }

    private sealed record Envelope<T>(T? Data);
    private sealed record Usage(List<FeatureUsage>? Features);
    private sealed record FeatureUsage(string FeatureCode, int Used);
    private sealed record OrganizationsPage(List<SuitesOrganization>? Data, int TotalItems, int PageNumber, int PageSize);

    #endregion
}
