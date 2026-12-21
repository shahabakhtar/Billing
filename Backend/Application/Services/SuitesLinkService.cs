using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.Services;

/// <summary>
/// Links an organization to its organization in Company Suits, then asks Suits to read the subscription from billing.
/// Suits also reads it in its daily sync, so a failed request here is caught up by then.
/// </summary>
public class SuitesLinkService
{
    public const int MaxPageSize = 50;
    public const string SuitesUnavailableMessage = "Company Suits did not answer. Try again in a moment.";
    public const string SyncFailedMessage = "Company Suits did not answer, so the plan and limits weren't sent. Try again in a moment.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IApplicationRepository _applications;
    private readonly ISuitesClient _suites;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;
    private readonly ILogger<SuitesLinkService> _logger;

    public SuitesLinkService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IApplicationRepository applications,
        ISuitesClient suites, ICurrentUser currentUser, TimeProvider clock, ILogger<SuitesLinkService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _applications = applications;
        _suites = suites;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
    }

    public async Task<SuitesOrganizationListDto> GetSuitesOrganizations(
        Guid organizationId, SuitesOrganizationsRequest request, CancellationToken cancellationToken = default)
    {
        await ReadOrganizationAsync(organizationId);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        SuitesOrganizationPage page;
        try
        {
            page = await _suites.GetOrganizationsAsync(request.Search, pageNumber, pageSize, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Listing the organizations in Company Suits failed.");
            throw new UserVisibleException(SuitesUnavailableMessage);
        }

        var suitesIds = page.Items.Select(item => item.Id).ToList();
        var linked = await _organizations.GetListBySpec(new OrganizationSpecification
        {
            SuitesOrganizationIds = suitesIds,
            IgnoreQueryFilters = true,
            IncludeApplications = true
        });

        return new SuitesOrganizationListDto
        {
            TotalItems = page.TotalItems,
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            Items = page.Items.Select(item =>
            {
                var owner = linked.FirstOrDefault(organization => SuitesLink(organization)?.ExternalOrganizationId == item.Id);
                return new SuitesOrganizationItemDto
                {
                    Id = item.Id,
                    Name = item.Name,
                    Slug = item.Slug,
                    IsActive = item.IsActive,
                    CreatedAt = item.CreatedAt,
                    OwnerName = item.OwnerName,
                    OwnerEmail = item.OwnerEmail,
                    LinkedOrganizationId = owner?.Id,
                    LinkedOrganizationName = owner?.Name
                };
            }).ToList()
        };
    }

    /// <param name="suitesOrganizationId">Empty for the Suits organization this one is linked to.</param>
    public async Task<SuitesUsageDto> GetUsage(Guid organizationId, string? suitesOrganizationId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        suitesOrganizationId = string.IsNullOrWhiteSpace(suitesOrganizationId)
            ? SuitesLink(organization)?.ExternalOrganizationId ?? throw new UserVisibleException($"{organization.Name} is not linked to Company Suits.")
            : suitesOrganizationId.Trim();

        var problems = await FindLinkProblemsAsync(organization, suitesOrganizationId);
        return await CheckUsageAsync(organization, suitesOrganizationId, problems, cancellationToken);
    }

    public async Task<SuitesSyncResultDto> Link(Guid organizationId, SuitesLinkRequest request, CancellationToken cancellationToken = default)
    {
        var suitesOrganizationId = request.SuitesOrganizationId?.Trim();
        if (string.IsNullOrEmpty(suitesOrganizationId))
            throw new UserVisibleException("Choose an organization in Company Suits.");

        var organization = await ReadOrganizationAsync(organizationId);
        var problems = await FindLinkProblemsAsync(organization, suitesOrganizationId);
        if (problems.Count > 0)
            throw new UserVisibleException(problems[0]);
        var usage = await CheckUsageAsync(organization, suitesOrganizationId, problems, cancellationToken);
        if (!usage.CanLink)
            throw new UserVisibleException(usage.Problems[0]);

        var link = new OrganizationApplication
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            ApplicationId = Applications.SuitesId,
            ExternalOrganizationId = suitesOrganizationId,
            ProvisionedAt = _clock.GetUtcNow().UtcDateTime,
            LinkedBy = _currentUser.UserId
        };
        await _organizations.Add(link);
        return await SyncLinkAsync(link, cancellationToken);
    }

    public async Task<SuitesSyncResultDto> Sync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        var link = SuitesLink(organization) ?? throw new UserVisibleException($"{organization.Name} is not linked to Company Suits.");
        link.Organization = null!;

        var result = await SyncLinkAsync(link, cancellationToken);
        if (!result.Synced)
            throw new UserVisibleException(SyncFailedMessage);
        return result;
    }

    #region Private helpers

    private async Task<Organization> ReadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeApplications = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private static OrganizationApplication? SuitesLink(Organization organization)
        => organization.Applications.FirstOrDefault(link => link.ApplicationId == Applications.SuitesId);

    // Problems that need no answer from Suits: who is linked to what.
    private async Task<List<string>> FindLinkProblemsAsync(Organization organization, string suitesOrganizationId)
    {
        var problems = new List<string>();
        if (SuitesLink(organization) != null)
            problems.Add($"{organization.Name} is already linked to Company Suits.");

        var other = await _organizations.GetBySpec(new OrganizationSpecification { SuitesOrganizationId = suitesOrganizationId, IgnoreQueryFilters = true });
        if (other != null && other.Id != organization.Id)
            problems.Add($"This organization in Company Suits is already linked to {other.Name}.");
        return problems;
    }

    private async Task<SuitesUsageDto> CheckUsageAsync(
        Organization organization, string suitesOrganizationId, List<string> problems, CancellationToken cancellationToken)
    {
        var subscription = await ReadSubscriptionAsync(organization.Id, isCurrent: true) ?? await ReadSubscriptionAsync(organization.Id, isCurrent: null);
        var planApplication = subscription?.PlanApplications.FirstOrDefault(item => item.ApplicationId == Applications.SuitesId);
        var isUnrestricted = subscription?.BillingPlanVersion.Plan.IsUnrestricted == true;
        if (subscription == null)
            problems.Add("There is no subscription to send to Company Suits.");
        else if (!isUnrestricted && planApplication?.Features.Any(feature => feature.IsEnabled) != true)
            problems.Add("The plan doesn't include Suites, so there is nothing to send to Company Suits.");

        var usage = await ReadUsageAsync(suitesOrganizationId, cancellationToken);
        var suites = (await _applications.GetListBySpec(new ApplicationSpecification { Ids = [Applications.SuitesId], IncludeFeatures = true })).Single();

        var features = new List<SuitesFeatureUsageDto>();
        foreach (var feature in suites.Features.OrderBy(item => item.SortOrder))
        {
            if (!usage.TryGetValue(feature.Code, out var used))
                continue;
            var planFeature = planApplication?.Features.FirstOrDefault(item => item.ApplicationFeatureId == feature.Id && item.IsEnabled);
            var row = ToFeatureUsage(feature, used, planFeature, isUnrestricted);
            if (!row.Fits)
                problems.Add($"{row.Name}: {used} in use, but this plan allows at most {row.Max}.");
            features.Add(row);
        }

        return new SuitesUsageDto { Status = subscription?.Status, Problems = problems, CanLink = problems.Count == 0, Features = features };
    }

    private static SuitesFeatureUsageDto ToFeatureUsage(ApplicationFeature feature, int used, SubscriptionPlanFeature? planFeature, bool isUnrestricted)
    {
        var row = new SuitesFeatureUsageDto { ApplicationFeatureId = feature.Id, Name = feature.Name, Used = used, Fits = true };
        if (isUnrestricted)
        {
            row.InPlan = true;
            row.IsUnlimited = true;
            return row;
        }
        // A feature the plan leaves out is not checked, as when choosing a plan.
        if (planFeature == null)
            return row;

        row.InPlan = true;
        row.IsUnlimited = planFeature.IsUnlimited;
        if (planFeature.IsUnlimited)
            return row;

        row.Included = planFeature.Quantity ?? 0;
        row.Max = row.Included + planFeature.MaxAdditionalQuantity;
        var limit = new FeatureLimit(planFeature.Quantity, planFeature.IsUnlimited, planFeature.MaxAdditionalQuantity, planFeature.AdditionalQuantityStep);
        row.Fits = BillingPricing.ExtraUnitsFor(limit, used).Fits;
        return row;
    }

    private Task<TenantSubscription?> ReadSubscriptionAsync(Guid organizationId, bool? isCurrent)
        => _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = isCurrent,
            NewestFirst = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });

    private async Task<IReadOnlyDictionary<string, int>> ReadUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken)
    {
        try
        {
            return await _suites.GetUsageAsync(suitesOrganizationId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Reading the usage of Company Suits organization {SuitesOrganizationId} failed.", suitesOrganizationId);
            throw new UserVisibleException(ChoosePlanService.UsageUnavailableMessage);
        }
    }

    private async Task<SuitesSyncResultDto> SyncLinkAsync(OrganizationApplication link, CancellationToken cancellationToken)
    {
        var synced = true;
        try
        {
            await _suites.SyncAsync(link.ExternalOrganizationId, cancellationToken);
            link.SyncedAt = _clock.GetUtcNow().UtcDateTime;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Asking Company Suits to sync organization {SuitesOrganizationId} failed.", link.ExternalOrganizationId);
            link.SyncFailedAt = _clock.GetUtcNow().UtcDateTime;
            synced = false;
        }
        await _organizations.Update(link);
        return new SuitesSyncResultDto { Synced = synced, SyncedAt = link.SyncedAt };
    }

    #endregion
}
