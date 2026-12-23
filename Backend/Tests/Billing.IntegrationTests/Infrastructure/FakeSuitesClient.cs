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

    /// <summary>Owner emails Suites holds as admin accounts.</summary>
    public HashSet<string> AdminEmails { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> TakenSlugs { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Owner emails whose check fails, as if Suites did not answer.</summary>
    public HashSet<string> UnreachableEmails { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Billing organizations whose create fails, as if Suites did not answer.</summary>
    public HashSet<Guid> Unreachable { get; } = [];
    /// <summary>Every organization Suites created, with the id it gave.</summary>
    public List<(SuitesNewOrganization Request, string Id)> Created { get; } = [];

    public Task<SuitesOrganizationCheck> CheckOrganizationAsync(string slug, string ownerEmail, CancellationToken cancellationToken = default)
    {
        if (UnreachableEmails.Contains(ownerEmail))
            throw new HttpRequestException("Suites is unavailable.");
        return Task.FromResult(new SuitesOrganizationCheck(!TakenSlugs.Contains(slug), false, AdminEmails.Contains(ownerEmail)));
    }

    public Task<SuitesCreatedOrganization> CreateOrganizationAsync(SuitesNewOrganization organization, CancellationToken cancellationToken = default)
    {
        if (Unreachable.Contains(organization.BillingOrganizationId))
            throw new HttpRequestException("Suites is unavailable.");
        lock (Created)
        {
            var existing = Created.FirstOrDefault(item => item.Request.BillingOrganizationId == organization.BillingOrganizationId);
            if (existing.Id != null)
                return Task.FromResult(new SuitesCreatedOrganization(existing.Id, false, false));

            var id = Guid.NewGuid().ToString();
            Created.Add((organization, id));
            TakenSlugs.Add(organization.Slug);
            return Task.FromResult(new SuitesCreatedOrganization(id, false, true));
        }
    }
}
