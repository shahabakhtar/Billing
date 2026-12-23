using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Exceptions;
using Billing.Application.Services;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.AppJobs;

/// <summary>Creates a new organization in Company Suits and links it. Safe to run again after a failure.</summary>
public class SuitesSetupService
{
    // Enough for any real clash; past it something is wrong and the setup fails instead of trying forever.
    private const int MaxSlugNumber = 50;

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly SuitesSubscriptionService _suitesSubscriptions;
    private readonly ISuitesClient _suites;
    private readonly IAppJobQueue _jobs;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;
    private readonly ILogger<SuitesSetupService> _logger;

    public SuitesSetupService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, SuitesSubscriptionService suitesSubscriptions,
        ISuitesClient suites, IAppJobQueue jobs, ICurrentUser currentUser, TimeProvider clock, ILogger<SuitesSetupService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _suitesSubscriptions = suitesSubscriptions;
        _suites = suites;
        _jobs = jobs;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Does nothing when the organization is already linked or its plan has no Company Suits. Throws when Suits fails, so the job is tried again.</summary>
    public async Task SetUpAsync(Guid organizationId, Guid? startedByUserId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        if (SuitesLink(organization) != null || !await PlanIncludesSuitesAsync(organizationId))
            return;

        var subscription = await _suitesSubscriptions.GetSubscriptionForNewLink(organizationId)
            ?? throw new InvalidOperationException($"Organization {organizationId} has no subscription to send to Company Suits.");
        var detail = organization.Detail ?? throw new InvalidOperationException($"Organization {organizationId} has no details.");
        var owner = detail.OwnerUser ?? throw new InvalidOperationException($"Organization {organizationId} has no owner.");

        var slug = await FreeSlugAsync(organization.Slug, owner.Email, cancellationToken);
        var created = await _suites.CreateOrganizationAsync(new SuitesNewOrganization(
            organization.Id, organization.Name, slug, detail.CountryCode,
            new SuitesNewOwner(owner.FirstName, owner.LastName, owner.Email), subscription), cancellationToken);

        var other = await _organizations.GetBySpec(new OrganizationSpecification { SuitesOrganizationId = created.OrganizationId, IgnoreQueryFilters = true });
        if (other != null)
            throw new InvalidOperationException($"Company Suits organization {created.OrganizationId} is already linked to billing organization {other.Id}.");

        var now = _clock.GetUtcNow().UtcDateTime;
        await _organizations.Add(new OrganizationApplication
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            ApplicationId = Applications.SuitesId,
            ExternalOrganizationId = created.OrganizationId,
            ProvisionedAt = now,
            LinkedBy = startedByUserId,
            // Suits saved the subscription while it created the organization.
            SyncedAt = now
        });
        _logger.LogInformation("Organization {OrganizationId} was {Action} Company Suits organization {SuitesOrganizationId}.",
            organization.Id, created.Created ? "created as" : "linked to the existing", created.OrganizationId);
    }

    public async Task QueueAgainAsync(Guid organizationId)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        if (SuitesLink(organization) != null)
            throw new UserVisibleException($"{organization.Name} is already linked to Company Suits.");
        if (!await PlanIncludesSuitesAsync(organizationId))
            throw new UserVisibleException($"{organization.Name}'s plan does not include Company Suits.");

        _jobs.QueueSuitesSetup(organizationId, _currentUser.UserId);
    }

    #region Private helpers

    private async Task<Organization> ReadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private static OrganizationApplication? SuitesLink(Organization organization)
        => organization.Applications.FirstOrDefault(link => link.ApplicationId == Applications.SuitesId);

    private async Task<bool> PlanIncludesSuitesAsync(Guid organizationId)
    {
        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });
        return subscription?.PlanApplications.Any(application => application.ApplicationId == Applications.SuitesId) == true;
    }

    // Suits keeps its own slugs. Billing's slug is kept, and only Suits gets "acme-2", "acme-3" when "acme" is taken there.
    private async Task<string> FreeSlugAsync(string slug, string ownerEmail, CancellationToken cancellationToken)
    {
        for (var number = 1; number <= MaxSlugNumber; number++)
        {
            var candidate = number == 1 ? slug : $"{slug}-{number}";
            var check = await _suites.CheckOrganizationAsync(candidate, ownerEmail, cancellationToken);
            if (check.SlugAvailable)
                return candidate;
        }
        throw new InvalidOperationException($"No free slug for {slug} in Company Suits up to {slug}-{MaxSlugNumber}.");
    }

    #endregion
}
