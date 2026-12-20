using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Billing.Application.Abstractions;
using Billing.Application.Config;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Products;

public sealed class SuitesClient : ISuitesClient
{
    private readonly HttpClient _http;
    private readonly SuitesConfig _config;

    public SuitesClient(HttpClient http, IOptions<SuitesConfig> config)
    {
        _http = http;
        _config = config.Value;
    }

    public async Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_config.BaseUrl) || string.IsNullOrWhiteSpace(_config.SigningSecret))
            throw new InvalidOperationException("Products:Suites:BaseUrl and Products:Suites:SigningSecret are required to read usage from Suites.");

        var path = $"/api/integrations/billing/organizations/{Uri.EscapeDataString(suitesOrganizationId)}/usage";
        using var request = new HttpRequestMessage(HttpMethod.Get, _config.BaseUrl.TrimEnd('/') + path);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        request.Headers.Add("X-Timestamp", timestamp);
        request.Headers.Add("X-Signature", Sign(_config.SigningSecret, timestamp, "GET", path, body: ""));

        Envelope? envelope;
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            envelope = await response.Content.ReadFromJsonAsync<Envelope>(cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient reports a timeout as a cancellation, which callers would take for the application shutting down.
            throw new TimeoutException("Suites did not answer in time.", exception);
        }
        if (envelope?.Data?.Features is not { Count: > 0 } features)
            throw new HttpRequestException("Suites answered without any usage.");
        return features.ToDictionary(feature => feature.FeatureCode, feature => feature.Used);
    }

    /// <summary>Company Suits computes the same value (BillingSignatureHelper); a change here must be made there too.</summary>
    public static string Sign(string secret, string timestamp, string method, string path, string body)
    {
        var payload = $"{timestamp}.{method}.{path}.{body}";
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    #region Private helpers

    private sealed record Envelope(Usage? Data);
    private sealed record Usage(List<FeatureUsage>? Features);
    private sealed record FeatureUsage(string FeatureCode, int Used);

    #endregion
}
