using Billing.Application.Abstractions;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Test double for ISuitesClient. Organizations not set up by a test are not answered.</summary>
public sealed class FakeSuitesClient : ISuitesClient
{
    public Dictionary<string, IReadOnlyDictionary<string, int>> Usage { get; } = [];

    public Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
        => Usage.TryGetValue(suitesOrganizationId, out var usage)
            ? Task.FromResult(usage)
            : throw new HttpRequestException("Suites is unavailable.");
}
