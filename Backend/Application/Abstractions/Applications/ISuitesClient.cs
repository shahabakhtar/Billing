using Billing.Application.DTO;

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

    /// <summary>Whether the slug is free in Suites and what Suites knows about the owner's email. Throws when Suites does not answer.</summary>
    Task<SuitesOrganizationCheck> CheckOrganizationAsync(string slug, string ownerEmail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the organization in Suites with its subscription, and Suites emails the owner an invitation. When billing's
    /// organization is already in Suites, answers with that one instead. Throws when Suites does not answer or refuses.
    /// </summary>
    Task<SuitesCreatedOrganization> CreateOrganizationAsync(SuitesNewOrganization organization, CancellationToken cancellationToken = default);
}

public sealed record SuitesOrganizationCheck(bool SlugAvailable, bool OwnerHasAccount, bool OwnerIsAdminAccount);

/// <summary>Company Suits reads this shape (BillingCreateOrganizationRequest); a change there must be made here too.</summary>
public sealed record SuitesNewOrganization(
    Guid BillingOrganizationId, string Name, string Slug, string CountryCode, SuitesNewOwner Owner, SuitesSubscriptionDto Subscription);

public sealed record SuitesNewOwner(string FirstName, string LastName, string Email);

public sealed record SuitesCreatedOrganization(string OrganizationId, bool OwnerHasAccount, bool Created);

/// <summary>Company Suits sends this shape (BillingOrganizationDto); a change there must be made here too.</summary>
public sealed record SuitesOrganization(
    string Id, string Name, string Slug, bool IsActive, DateTime CreatedAt, string? OwnerName, string? OwnerEmail);

public sealed record SuitesOrganizationPage(IReadOnlyList<SuitesOrganization> Items, int TotalItems, int PageNumber, int PageSize);
