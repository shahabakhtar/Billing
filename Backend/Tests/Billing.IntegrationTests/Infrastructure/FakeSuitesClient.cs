using Billing.Application.Abstractions;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Test double for ISuitesClient. Organizations not set up by a test are not answered.</summary>
public sealed class FakeSuitesClient : ISuitesClient
{
    public Dictionary<string, IReadOnlyDictionary<string, int>> Usage { get; } = [];
    public List<SuitesOrganization> Organizations { get; } = [];
    /// <summary>Suites organizations whose sync fails, as if Suites did not answer.</summary>
    public HashSet<string> SyncFails { get; } = [];
    public List<string> Synced { get; } = [];

    public Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
        => Usage.TryGetValue(suitesOrganizationId, out var usage)
            ? Task.FromResult(usage)
            : throw new HttpRequestException("Suites is unavailable.");

    public Task<SuitesOrganizationPage> GetOrganizationsAsync(string? search, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var found = Organizations
            .Where(organization => string.IsNullOrWhiteSpace(search)
                || organization.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || organization.Slug.Contains(search, StringComparison.OrdinalIgnoreCase)
                || organization.OwnerEmail?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
            .OrderBy(organization => organization.Name)
            .ToList();
        var page = found.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new SuitesOrganizationPage(page, found.Count, pageNumber, pageSize));
    }

    public Task SyncAsync(string suitesOrganizationId, CancellationToken cancellationToken = default)
    {
        if (SyncFails.Contains(suitesOrganizationId))
            throw new HttpRequestException("Suites is unavailable.");
        Synced.Add(suitesOrganizationId);
        return Task.CompletedTask;
    }
}
