using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Plans are created and edited whole: the basics and the current version with its applications, features and prices.
/// A draft may be saved incomplete and goes on sale only when published. Plans are never deleted. Running
/// subscriptions keep their own copy, so an edit applies from the next renewal.
/// </summary>
public sealed class PlanService
{
    public const int MaxPageSize = 100;

    private readonly IPlanRepository _plans;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IOrganizationRepository _organizations;
    private readonly TimeProvider _clock;

    public PlanService(IPlanRepository plans, ISubscriptionRepository subscriptions, IOrganizationRepository organizations, TimeProvider clock)
    {
        _plans = plans;
        _subscriptions = subscriptions;
        _organizations = organizations;
        _clock = clock;
    }

    public async Task<PaginatedResponse<PlanDto>> GetList(PaginationRequest? request)
    {
        var specification = new PlanSpecification
        {
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SortBy = request?.SortBy ?? "",
            SortDescending = string.Equals(request?.SortMode, "desc", StringComparison.OrdinalIgnoreCase)
        };
        specification.BindFilters(request?.Filters);
        var page = await _plans.GetPaginatedListBySpec(specification, Page(request), plan => new PlanDto
        {
            Id = plan.Id,
            Code = plan.Code,
            Name = plan.Name,
            Interval = plan.Interval,
            IsActive = plan.IsActive,
            IsPublic = plan.IsPublic,
            IsUnrestricted = plan.IsUnrestricted,
            CreatedAt = plan.CreatedAt,
            CurrentVersion = plan.Versions
                .Where(version => version.IsCurrent)
                .Select(version => new PlanVersionSummaryDto
                {
                    VersionNumber = version.VersionNumber,
                    Status = version.Status,
                    TrialDays = version.TrialDays,
                    ApplicationCount = version.Applications.Count,
                    ApplicationNames = version.Applications.OrderBy(application => application.SortOrder).Select(application => application.Application.Name).ToList(),
                    ActivePriceCount = version.Prices.Count(price => price.IsActive),
                    PublishScheduledAt = version.PublishScheduledAt
                })
                .First()
        });

        var planIds = page.Items.Select(plan => plan.Id).ToList();
        var current = await _subscriptions.GetListBySpec(
            new SubscriptionSpecification { PlanIds = planIds, IsCurrent = true, IgnoreQueryFilters = true },
            subscription => subscription.BillingPlanVersion.BillingPlanId);
        foreach (var plan in page.Items)
            plan.CurrentSubscriptionCount = current.Count(planId => planId == plan.Id);
        return page;
    }

    /// <summary>Organizations whose current subscription is on the plan, newest first. The search matches the organization's name.</summary>
    public async Task<PaginatedResponse<PlanOrganizationDto>> GetOrganizations(Guid id, PaginationRequest? request)
    {
        if (!await _plans.AnyBySpec(new PlanSpecification { Id = id }))
            throw new NotFoundException("Plan", id);

        var specification = new SubscriptionSpecification { PlanId = id, IsCurrent = true, IgnoreQueryFilters = true, NewestFirst = true };
        if (!string.IsNullOrWhiteSpace(request?.SearchTerm))
            specification.TenantIds = await _organizations.GetListBySpec(
                new OrganizationSpecification { SearchTerm = request.SearchTerm }, organization => organization.Id);

        var page = await _subscriptions.GetPaginatedListBySpec(specification, Page(request), subscription => new PlanOrganizationDto
        {
            OrganizationId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            Status = subscription.Status,
            RegionName = subscription.PlanPrice != null ? subscription.PlanPrice.Region.Name : subscription.BillingPlanPrice.Region.Name,
            GatewayName = subscription.PlanPrice != null ? subscription.PlanPrice.Gateway.Name : subscription.BillingPlanPrice.Gateway.Name,
            CurrentPeriodStart = subscription.CurrentPeriodStart,
            CurrentPeriodEnd = subscription.CurrentPeriodEnd,
            TrialEndsAt = subscription.TrialEndsAt,
            StartedAt = subscription.StartedAt
        });

        var names = await _organizations.GetListBySpec(
            new OrganizationSpecification { Ids = page.Items.Select(row => row.OrganizationId).ToList() },
            organization => new { organization.Id, organization.Name });
        foreach (var row in page.Items)
            row.OrganizationName = names.FirstOrDefault(organization => organization.Id == row.OrganizationId)?.Name ?? "";
        return page;
    }

    public async Task<PlanDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(WholePlan(id, tracked: false)) ?? throw new NotFoundException("Plan", id);
        var subscriptions = await _subscriptions.GetListBySpec(
            new SubscriptionSpecification { PlanId = id, IgnoreQueryFilters = true }, subscription => subscription.IsCurrent);
        var version = plan.Versions.Single();

        return new PlanDetailsDto
        {
            Id = plan.Id,
            Code = plan.Code,
            Name = plan.Name,
            Description = plan.Description,
            Interval = plan.Interval,
            IsActive = plan.IsActive,
            IsPublic = plan.IsPublic,
            IsUnrestricted = plan.IsUnrestricted,
            HasSubscriptions = subscriptions.Count > 0,
            CurrentSubscriptionCount = subscriptions.Count(isCurrent => isCurrent),
            CreatedAt = plan.CreatedAt,
            UpdatedAt = plan.UpdatedAt,
            RowVersion = plan.Version,
            CurrentVersion = new PlanVersionDto
            {
                Id = version.Id,
                VersionNumber = version.VersionNumber,
                Status = version.Status,
                PublishedAt = version.PublishedAt,
                PublishScheduledAt = version.PublishScheduledAt,
                TrialDays = version.TrialDays,
                SeatBillingModel = version.SeatBillingModel,
                Applications = MapApplications(version),
                Prices = PlanPriceService.MapPrices(version)
            }
        };
    }

    /// <summary>Creates the plan as a draft, with whatever applications, features and prices are sent.</summary>
    public async Task<PlanDetailsDto> Create(SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var now = Now();
        var wanted = request.CurrentVersion;
        var version = new BillingPlanVersion
        {
            Id = Guid.NewGuid(),
            VersionNumber = 1,
            Status = BillingPlanVersionStatus.Draft,
            IsCurrent = true,
            TrialDays = wanted?.TrialDays ?? 0,
            SeatBillingModel = wanted?.SeatBillingModel ?? SeatBillingModel.PerSeat,
            CreatedAt = now
        };
        var plan = new BillingPlan
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Description = (request.Description ?? string.Empty).Trim(),
            Interval = request.Interval,
            IsPublic = request.IsPublic,
            IsActive = false,
            CreatedAt = now,
            Versions = [version]
        };
        await ThrowIfNameUsed(plan.Name, null, cancellationToken);
        var typed = PlanCode.FromRequest(request.Code);
        if (typed != null)
            await ThrowIfCodeUsed(typed, null, cancellationToken);
        if (wanted?.Applications != null)
            ApplyApplications(version, wanted.Applications, await GetCatalogAsync(cancellationToken));

        // Prices are checked against the saved features (their names and extras), so the plan is saved first and the
        // prices second, in one transaction: a price error leaves nothing behind.
        await using var transaction = _plans.BeginTransaction();

        // Two admins saving at once can pick the same code; the unique code index refuses the second. A made-up code
        // then takes the next free suffix; a typed code is reported as taken.
        for (var attempt = 1; ; attempt++)
        {
            plan.Code = typed ?? await MakeCodeFromName(plan.Name, cancellationToken);
            var result = await _plans.SavePlanAsync(plan, isNew: true, expectedVersion: null, cancellationToken);
            if (result == PlanSaveResult.Saved)
                break;
            if (result == PlanSaveResult.NameUsed)
                throw NameUsedError(plan.Name);
            if (typed != null)
                throw CodeUsedError(typed);
            if (attempt == 3)
                throw new UserVisibleException("The plan couldn't be saved. Try again.", key: nameof(SavePlanRequest.Code));
        }

        if (wanted?.Prices != null)
            await SaveDraftPricesAsync(plan.Id, wanted.Prices, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await Get(plan.Id, cancellationToken);
    }

    /// <summary>
    /// Saves the whole plan. A draft takes everything sent. A published plan keeps its applications, features, billing
    /// model and interval (a new version will allow changing them); its basics can change, and its prices are added or
    /// replaced (the old row is kept). A price left out is not touched: switching a price off is its own action.
    /// </summary>
    /// <summary>Deletes a draft that was never published and never subscribed to, with its applications and prices.</summary>
    public async Task Delete(Guid id, uint? rowVersion, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(WholePlan(id, tracked: true)) ?? throw new NotFoundException("Plan", id);
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        if (rowVersion != null && rowVersion != plan.Version)
            throw ChangedByAnotherAdminError();

        var neverPublished = plan.Versions.All(version =>
            version.Status == BillingPlanVersionStatus.Draft && version.PublishedAt == null && version.VersionNumber == 1);
        if (!neverPublished)
            throw new UserVisibleException($"{plan.Name} has been published, so it can't be deleted. Switch it off instead.");
        if (await _subscriptions.AnyBySpec(new SubscriptionSpecification { PlanId = id, IgnoreQueryFilters = true }))
            throw new UserVisibleException($"Organizations have subscribed to {plan.Name}, so it can't be deleted.");

        ThrowIfNotSaved(await _plans.DeletePlanAsync(plan, rowVersion, cancellationToken), plan);
    }

    public async Task<PlanDetailsDto> Update(Guid id, SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        await ThrowIfNameUsed(name, id, cancellationToken);

        var plan = await _plans.GetBySpec(WholePlan(id, tracked: true)) ?? throw new NotFoundException("Plan", id);
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        if (request.RowVersion != null && request.RowVersion != plan.Version)
            throw ChangedByAnotherAdminError();

        var version = plan.Versions.Single();
        var isDraft = version.Status == BillingPlanVersionStatus.Draft;
        var wanted = request.CurrentVersion;
        if (wanted != null && version.SeatBillingModel != wanted.SeatBillingModel && !isDraft)
            throw new UserVisibleException(
                $"{plan.Name} is published, so its seat model can't change. A new version will allow it.",
                key: nameof(SavePlanVersionRequest.SeatBillingModel));

        var hasSubscriptions = await _subscriptions.AnyBySpec(new SubscriptionSpecification { PlanId = id, IgnoreQueryFilters = true });
        if (plan.Interval != request.Interval && hasSubscriptions)
            throw new UserVisibleException(
                $"Organizations have subscribed to {plan.Name}, so its interval can't change. Create another plan for another interval.",
                key: nameof(SavePlanRequest.Interval));

        // A blank code keeps the current one.
        var typed = PlanCode.FromRequest(request.Code);
        if (typed != null && !string.Equals(typed, plan.Code, StringComparison.OrdinalIgnoreCase))
        {
            if (hasSubscriptions)
                throw new UserVisibleException(
                    $"Organizations have subscribed to {plan.Name}, so its code can't change.",
                    key: nameof(SavePlanRequest.Code));
            await ThrowIfCodeUsed(typed, id, cancellationToken);
            plan.Code = typed;
        }

        plan.Name = name;
        plan.Description = (request.Description ?? string.Empty).Trim();
        plan.Interval = request.Interval;
        plan.IsPublic = request.IsPublic;
        // Always set, so the plan row is saved and its concurrency check runs even when only child rows change.
        plan.UpdatedAt = Now();

        if (wanted != null)
        {
            version.TrialDays = wanted.TrialDays;
            version.SeatBillingModel = wanted.SeatBillingModel;
            if (wanted.Applications != null)
            {
                if (isDraft)
                    ApplyApplications(version, wanted.Applications, await GetCatalogAsync(cancellationToken));
                else
                    ThrowIfApplicationsChanged(plan, version, wanted.Applications);
            }
        }

        if (!isDraft && wanted?.Prices != null)
        {
            var regions = await GetRegionsAsync(cancellationToken);
            var newPrices = PlanPriceService.ApplyPublishedPrices(version, wanted.Prices, regions, plan.UpdatedAt.Value);
            ThrowIfNotSaved(await _plans.ReplacePricesAsync(plan, newPrices, request.RowVersion, cancellationToken), plan);
        }
        else if (isDraft && wanted?.Prices != null)
        {
            await using var transaction = _plans.BeginTransaction();
            ThrowIfNotSaved(await _plans.SavePlanAsync(plan, isNew: false, request.RowVersion, cancellationToken), plan);
            await SaveDraftPricesAsync(id, wanted.Prices, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            ThrowIfNotSaved(await _plans.SavePlanAsync(plan, isNew: false, request.RowVersion, cancellationToken), plan);
        }

        return await Get(id, cancellationToken);
    }

    public Task<List<PlanCatalogApplicationDto>> GetApplicationsWithFeatures(CancellationToken cancellationToken = default)
        => _plans.GetApplicationsWithFeaturesAsync(cancellationToken);

    public async Task<PlanApplicationsDto> GetPlanApplications(Guid id, CancellationToken cancellationToken = default)
        => await _plans.GetPlanApplicationsAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);

    /// <summary>
    /// The applications step on its own: replaces the draft's applications and features with the request, in its order.
    /// Extra prices of features that are removed, or no longer sell extras, are removed from the prices too.
    /// </summary>
    public async Task<PlanApplicationsDto> SavePlanApplications(Guid id, SavePlanApplicationsRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(WholePlan(id, tracked: true)) ?? throw new NotFoundException("Plan", id);
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        if (request.RowVersion != null && request.RowVersion != plan.Version)
            throw ChangedByAnotherAdminError();
        var version = plan.Versions.Single();
        if (version.Status != BillingPlanVersionStatus.Draft)
            throw PublishedApplicationsError(plan);

        ApplyApplications(version, request.Applications, await GetCatalogAsync(cancellationToken));
        plan.UpdatedAt = Now();
        ThrowIfNotSaved(await _plans.SavePlanAsync(plan, isNew: false, request.RowVersion, cancellationToken), plan);
        return await GetPlanApplications(id, cancellationToken);
    }

    // The saved plan is read again in the same unit of work, so features added by this save come back with their
    // names and ids, which the price rules use.
    private async Task SaveDraftPricesAsync(Guid id, List<SavePlanPriceRequest> prices, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetBySpec(WholePlan(id, tracked: true)) ?? throw new NotFoundException("Plan", id);
        PlanPriceService.ApplyDraftPrices(plan.Versions.Single(), prices, await GetRegionsAsync(cancellationToken), Now());
        ThrowIfNotSaved(await _plans.SavePlanAsync(plan, isNew: false, expectedVersion: null, cancellationToken), plan);
    }

    private static void ApplyApplications(
        BillingPlanVersion version, List<SavePlanApplicationRequest> wanted, Dictionary<Guid, PlanCatalogApplicationDto> catalog)
    {
        ValidateApplications(wanted, catalog);
        for (var index = 0; index < wanted.Count; index++)
        {
            var request = wanted[index];
            var planApplication = version.Applications.FirstOrDefault(existing => existing.ApplicationId == request.ApplicationId);
            if (planApplication == null)
            {
                planApplication = new BillingPlanApplication { ApplicationId = request.ApplicationId };
                version.Applications.Add(planApplication);
            }
            planApplication.SortOrder = index;
            SavePlanFeatures(planApplication, request.Features, version);
        }

        foreach (var removed in version.Applications.Where(existing => wanted.All(request => request.ApplicationId != existing.ApplicationId)).ToList())
        {
            RemoveExtraPrices(version, removed.Features.Select(feature => feature.Id));
            version.Applications.Remove(removed);
        }
    }

    // A published plan's applications are fixed; the same list may be sent back, in any order.
    private static void ThrowIfApplicationsChanged(BillingPlan plan, BillingPlanVersion version, List<SavePlanApplicationRequest> wanted)
    {
        var saved = version.Applications
            .SelectMany(planApplication => planApplication.Features.Select(feature => FeatureKey(
                planApplication.ApplicationId, feature.ApplicationFeatureId, feature.IsEnabled, feature.IsUnlimited,
                feature.Quantity, feature.MaxAdditionalQuantity, feature.AdditionalQuantityStep)))
            .Concat(version.Applications.Select(planApplication => planApplication.ApplicationId.ToString()))
            .ToHashSet();
        var sent = wanted
            .SelectMany(request => request.Features.Select(feature => FeatureKey(
                request.ApplicationId, feature.ApplicationFeatureId, feature.IsEnabled, feature.IsUnlimited,
                feature.Quantity, feature.MaxAdditionalQuantity, feature.AdditionalQuantityStep)))
            .Concat(wanted.Select(request => request.ApplicationId.ToString()))
            .ToHashSet();
        if (!saved.SetEquals(sent))
            throw PublishedApplicationsError(plan);
    }

    // The values as the plan stores them: a switched-off or unlimited feature keeps no numbers.
    private static string FeatureKey(
        Guid applicationId, Guid featureId, bool isEnabled, bool isUnlimited, int? quantity, int maxAdditional, int step)
    {
        var unlimited = isEnabled && isUnlimited;
        var counted = isEnabled && !isUnlimited;
        return $"{applicationId}/{featureId}/{isEnabled}/{unlimited}/{(counted ? quantity : null)}/{(counted ? maxAdditional : 0)}/{(counted ? step : 1)}";
    }

    private static UserVisibleException PublishedApplicationsError(BillingPlan plan)
        => ApplicationsStepError($"{plan.Name} is published, so its applications and features can't change. A new version will allow it.");

    private static List<PlanApplicationDto> MapApplications(BillingPlanVersion version)
        => version.Applications
            .OrderBy(planApplication => planApplication.SortOrder)
            .Select(planApplication => new PlanApplicationDto
            {
                ApplicationId = planApplication.ApplicationId,
                Name = planApplication.Application.Name,
                Features = planApplication.Features
                    .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                    .Select(feature => new PlanFeatureDto
                    {
                        ApplicationFeatureId = feature.ApplicationFeatureId,
                        Code = feature.ApplicationFeature.Code,
                        Name = feature.ApplicationFeature.Name,
                        Kind = feature.ApplicationFeature.Kind,
                        IsMandatory = feature.ApplicationFeature.IsMandatory,
                        IsEnabled = feature.IsEnabled,
                        IsUnlimited = feature.IsUnlimited,
                        Quantity = feature.Quantity,
                        MaxAdditionalQuantity = feature.MaxAdditionalQuantity,
                        AdditionalQuantityStep = feature.AdditionalQuantityStep
                    })
                    .ToList()
            })
            .ToList();

    private static void SavePlanFeatures(
        BillingPlanApplication planApplication, List<SavePlanFeatureRequest> wantedFeatures, BillingPlanVersion version)
    {
        foreach (var wanted in wantedFeatures)
        {
            var feature = planApplication.Features.FirstOrDefault(existing => existing.ApplicationFeatureId == wanted.ApplicationFeatureId);
            if (feature == null)
            {
                feature = new BillingPlanFeature
                {
                    ApplicationId = planApplication.ApplicationId,
                    ApplicationFeatureId = wanted.ApplicationFeatureId
                };
                planApplication.Features.Add(feature);
            }

            feature.IsEnabled = wanted.IsEnabled;
            feature.IsUnlimited = wanted.IsEnabled && wanted.IsUnlimited;
            feature.Quantity = wanted.IsEnabled && !wanted.IsUnlimited ? wanted.Quantity : null;
            feature.MaxAdditionalQuantity = wanted.IsEnabled && !wanted.IsUnlimited ? wanted.MaxAdditionalQuantity : 0;
            feature.AdditionalQuantityStep = wanted.IsEnabled && !wanted.IsUnlimited ? wanted.AdditionalQuantityStep : 1;
            if (feature.MaxAdditionalQuantity == 0)
                RemoveExtraPrices(version, [feature.Id]);
        }

        foreach (var removed in planApplication.Features.Where(existing => wantedFeatures.All(wanted => wanted.ApplicationFeatureId != existing.ApplicationFeatureId)).ToList())
        {
            RemoveExtraPrices(version, [removed.Id]);
            planApplication.Features.Remove(removed);
        }
    }

    private static void RemoveExtraPrices(BillingPlanVersion version, IEnumerable<Guid> planFeatureIds)
    {
        var ids = planFeatureIds.Where(id => id != Guid.Empty).ToHashSet();
        foreach (var price in version.Prices)
            price.FeatureExtras.RemoveAll(extra => ids.Contains(extra.BillingPlanFeatureId));
    }

    private static void ValidateApplications(List<SavePlanApplicationRequest> applications, Dictionary<Guid, PlanCatalogApplicationDto> catalog)
    {
        if (applications.Select(application => application.ApplicationId).Distinct().Count() != applications.Count)
            throw ApplicationsStepError("Each application can be in the plan only once.");

        foreach (var wanted in applications)
        {
            if (!catalog.TryGetValue(wanted.ApplicationId, out var application))
                throw ApplicationsStepError("Choose applications from the list. Inactive applications can't be added.");
            if (wanted.Features.Select(feature => feature.ApplicationFeatureId).Distinct().Count() != wanted.Features.Count)
                throw ApplicationsStepError($"Each feature of {application.Name} can be listed only once.");

            var features = application.Features.ToDictionary(feature => feature.Id);
            foreach (var mandatory in application.Features.Where(feature => feature.IsMandatory))
            {
                if (!wanted.Features.Any(feature => feature.ApplicationFeatureId == mandatory.Id && feature.IsEnabled))
                    throw ApplicationsStepError($"{mandatory.Name} is required in every plan that includes {application.Name}.");
            }

            foreach (var wantedFeature in wanted.Features)
            {
                if (!features.TryGetValue(wantedFeature.ApplicationFeatureId, out var feature))
                    throw ApplicationsStepError($"Choose features of {application.Name} from its list.");
                if (!wantedFeature.IsEnabled)
                    continue;
                if (feature.ParentFeatureId is { } parentId
                    && !wanted.Features.Any(other => other.ApplicationFeatureId == parentId && other.IsEnabled))
                {
                    throw ApplicationsStepError($"{feature.Name} in {application.Name} needs {features[parentId].Name}. Include it too, or leave {feature.Name} out.");
                }
                ValidateFeature(application, feature, wantedFeature);
            }
        }
    }

    private static void ValidateFeature(PlanCatalogApplicationDto application, PlanCatalogFeatureDto feature, SavePlanFeatureRequest wanted)
    {
        var label = $"{feature.Name} in {application.Name}";
        if (feature.Kind == Core.Domain.Entities.FeatureKind.Boolean)
        {
            if (wanted.IsUnlimited || wanted.Quantity != null || wanted.MaxAdditionalQuantity != 0)
                throw ApplicationsStepError($"{label} is on or off, so it takes no quantity, unlimited or extras.");
            return;
        }

        if (wanted.IsUnlimited)
        {
            if (wanted.Quantity != null || wanted.MaxAdditionalQuantity != 0)
                throw ApplicationsStepError($"{label} is unlimited, so it has no quantity and sells no extras.");
            return;
        }

        var minimum = feature.IsUsers ? 1 : 0;
        if (wanted.Quantity == null || wanted.Quantity < minimum)
            throw ApplicationsStepError($"Enter a quantity of {minimum} or more for {label}, or make it unlimited.");
        if (wanted.AdditionalQuantityStep < 1)
            throw ApplicationsStepError($"The pack size for {label} must be 1 or more.");
        if (wanted.MaxAdditionalQuantity < 0 || wanted.MaxAdditionalQuantity % wanted.AdditionalQuantityStep != 0)
            throw ApplicationsStepError($"The most extras for {label} must be 0 or more, in whole packs of {wanted.AdditionalQuantityStep}.");
    }

    private static UserVisibleException ApplicationsStepError(string message)
        => new(message, key: nameof(SavePlanVersionRequest.Applications));

    private static PlanSpecification WholePlan(Guid id, bool tracked)
        => new() { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = !tracked };

    private async Task<Dictionary<Guid, PlanCatalogApplicationDto>> GetCatalogAsync(CancellationToken cancellationToken)
        => (await _plans.GetApplicationsWithFeaturesAsync(cancellationToken)).ToDictionary(application => application.Id);

    private async Task<Dictionary<Guid, PlanPriceRegionDto>> GetRegionsAsync(CancellationToken cancellationToken)
        => (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);

    /// <summary>Whether another plan already has this name, ignoring case and outer spaces. Pass the plan being edited as exceptId.</summary>
    public async Task<PlanNameTakenDto> IsNameUsed(string? name, Guid? exceptId, CancellationToken cancellationToken = default)
        => new() { Taken = !string.IsNullOrWhiteSpace(name) && await _plans.IsNameUsedAsync(name, exceptId, cancellationToken) };

    /// <summary>Whether another plan already has this code, ignoring case and outer spaces. Pass the plan being edited as exceptId.</summary>
    public async Task<PlanCodeTakenDto> IsCodeUsed(string? code, Guid? exceptId, CancellationToken cancellationToken = default)
        => new() { Taken = PlanCode.FromRequest(code) != null && await _plans.IsCodeUsedAsync(code!, exceptId, cancellationToken) };

    private async Task<string> MakeCodeFromName(string name, CancellationToken cancellationToken)
    {
        var baseCode = PlanCode.FromName(name);
        return PlanCode.FirstFree(baseCode, await _plans.GetCodesStartingWithAsync(baseCode, cancellationToken));
    }

    private async Task ThrowIfCodeUsed(string code, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await _plans.IsCodeUsedAsync(code, exceptId, cancellationToken))
            throw CodeUsedError(code);
    }

    private static void ThrowIfNotSaved(PlanSaveResult result, BillingPlan plan)
    {
        switch (result)
        {
            case PlanSaveResult.NameUsed:
                throw NameUsedError(plan.Name);
            case PlanSaveResult.CodeUsed:
                throw CodeUsedError(plan.Code);
            case PlanSaveResult.ChangedByAnotherAdmin:
                throw ChangedByAnotherAdminError();
            case PlanSaveResult.PriceAlreadyExists:
                throw new UserVisibleException(
                    $"Another admin just added a price for the same region and gateway to {plan.Name}. Reload it and try again.",
                    key: nameof(SavePlanVersionRequest.Prices));
        }
    }

    private static UserVisibleException CodeUsedError(string code)
        => new($"A plan with the code {code} already exists.", key: nameof(SavePlanRequest.Code));

    private async Task ThrowIfNameUsed(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await _plans.IsNameUsedAsync(name, exceptId, cancellationToken))
            throw NameUsedError(name);
    }

    private static UserVisibleException NameUsedError(string name)
        => new($"A plan called {name} already exists.", key: nameof(SavePlanRequest.Name));

    private static UserVisibleException ChangedByAnotherAdminError()
        => new("Someone else changed this plan. Reload it and try again.", key: nameof(SavePlanRequest.RowVersion));

    private DateTime Now() => _clock.GetUtcNow().UtcDateTime;

    private static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };
}
