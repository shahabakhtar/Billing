namespace Billing.Application.Abstractions;

public interface ISuitesClient
{
    /// <summary>How much of each counted feature the organization uses now, by feature code. Throws when Suites does not answer.</summary>
    /// <param name="suitesOrganizationId">The organization's id in Suites.</param>
    Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken = default);

    /// <summary>Suites' organizations, by name. Throws when Suites does not answer.</summary>
    /// <param name="search">Part of the name, slug or owner's email.</param>
    Task<SuitesOrganizationPage> GetOrganizationsAsync(string? search, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Asks Suites to read the organization's subscription from billing now. Throws when Suites does not answer or refuses.</summary>
    Task SyncAsync(string suitesOrganizationId, CancellationToken cancellationToken = default);
}

/// <summary>Company Suits sends this shape (BillingOrganizationDto); a change there must be made here too.</summary>
public sealed record SuitesOrganization(
    string Id, string Name, string Slug, bool IsActive, DateTime CreatedAt, string? OwnerName, string? OwnerEmail);

public sealed record SuitesOrganizationPage(IReadOnlyList<SuitesOrganization> Items, int TotalItems, int PageNumber, int PageSize);
