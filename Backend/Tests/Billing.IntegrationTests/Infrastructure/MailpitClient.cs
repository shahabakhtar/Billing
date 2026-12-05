using System.Text.Json;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Reads Mailpit's inbox through its HTTP API.</summary>
public sealed class MailpitClient : IDisposable
{
    private readonly HttpClient _http;

    public MailpitClient(Uri baseAddress)
    {
        _http = new HttpClient { BaseAddress = baseAddress };
    }

    /// <summary>Waits until an email to <paramref name="toEmail"/> arrives, or returns null after the timeout.</summary>
    public async Task<MailpitMessage?> WaitForMessageToAsync(string toEmail, TimeSpan timeout)
    {
        var query = Uri.EscapeDataString($"to:\"{toEmail}\"");
        var deadline = DateTime.UtcNow + timeout;
        do
        {
            using var search = JsonDocument.Parse(await _http.GetStringAsync($"/api/v1/search?query={query}"));
            var messages = search.RootElement.GetProperty("messages");
            if (messages.GetArrayLength() > 0)
            {
                var id = messages[0].GetProperty("ID").GetString()!;
                using var full = JsonDocument.Parse(await _http.GetStringAsync($"/api/v1/message/{id}"));
                var root = full.RootElement;
                return new MailpitMessage(
                    root.GetProperty("Subject").GetString() ?? string.Empty,
                    root.GetProperty("From").GetProperty("Address").GetString() ?? string.Empty,
                    root.GetProperty("HTML").GetString() ?? string.Empty);
            }

            await Task.Delay(250);
        }
        while (DateTime.UtcNow < deadline);

        return null;
    }

    public void Dispose() => _http.Dispose();
}

public sealed record MailpitMessage(string Subject, string FromAddress, string Html);
