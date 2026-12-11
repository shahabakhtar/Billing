using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Plans are created as drafts and edited in steps; they go on sale only when published. Plans are never deleted.
/// Running subscriptions keep their own copy, so an edit applies from the next renewal.
/// </summary>
public sealed class PlanService
{
    public const int MaxPageSize = 100;

    private readonly IPlanRepository _plans;
    private readonly TimeProvider _clock;

    public PlanService(IPlanRepository plans, TimeProvider clock)
    {
        _plans = plans;
        _clock = clock;
    }

    public Task<PaginatedResponse<PlanDto>> GetList(PaginationRequest? request)
    {
        var specification = new PlanSpecification
        {
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SortBy = request?.SortBy ?? "",
            SortDescending = string.Equals(request?.SortMode, "desc", StringComparison.OrdinalIgnoreCase)
        };
        specification.BindFilters(request?.Filters);
        return _plans.GetPaginatedListBySpec(specification, Page(request), plan => new PlanDto
        {
            Id = plan.Id,
            Code = plan.Code,
            Name = plan.Name,
            Interval = plan.Interval,
            IsActive = plan.IsActive,
            IsPublic = plan.IsPublic,
            Status = plan.Versions.Where(version => version.IsCurrent).Select(version => version.Status).FirstOrDefault(),
            TrialDays = plan.Versions.Where(version => version.IsCurrent).Select(version => version.TrialDays).FirstOrDefault(),
            ApplicationCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Applications).Count(),
            PriceCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Prices).Count(price => price.IsActive),
            CreatedAt = plan.CreatedAt
        });
    }

    public async Task<PlanDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _plans.GetPlanDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);

    public async Task<PlanDetailsDto> Create(SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var version = new BillingPlanVersion
        {
            Id = Guid.NewGuid(),
            VersionNumber = 1,
            Status = BillingPlanVersionStatus.Draft,
            IsCurrent = true,
            TrialDays = request.TrialDays,
            SeatBillingModel = request.SeatBillingModel,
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

        return await Get(plan.Id, cancellationToken);
    }

    public async Task<PlanDetailsDto> Update(Guid id, SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        await ThrowIfNameUsed(name, id, cancellationToken);

        var plan = await _plans.GetPlanToEditAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);
        if (request.Version != null && request.Version != plan.Version)
            throw ChangedByAnotherAdminError();

        var current = plan.Versions.Single();
        if (current.SeatBillingModel != request.SeatBillingModel && current.Status != BillingPlanVersionStatus.Draft)
            throw new UserVisibleException(
                $"{plan.Name} is published, so its seat model can't change. A new version will allow it.",
                key: nameof(SavePlanRequest.SeatBillingModel));

        var hasSubscriptions = await _plans.HasSubscriptionsAsync(id, cancellationToken);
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
        // Always set, so the plan row is saved and its concurrency check runs even when only the version row changes.
        plan.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        current.TrialDays = request.TrialDays;
        current.SeatBillingModel = request.SeatBillingModel;

        switch (await _plans.SavePlanAsync(plan, isNew: false, request.Version, cancellationToken))
        {
            case PlanSaveResult.NameUsed:
                throw NameUsedError(name);
            case PlanSaveResult.CodeUsed:
                throw CodeUsedError(plan.Code);
            case PlanSaveResult.ChangedByAnotherAdmin:
                throw ChangedByAnotherAdminError();
        }

        return await Get(id, cancellationToken);
    }

    public Task<List<PlanCatalogApplicationDto>> GetApplicationsWithFeatures(CancellationToken cancellationToken = default)
        => _plans.GetApplicationsWithFeaturesAsync(cancellationToken);

    public async Task<PlanApplicationsDto> GetPlanApplications(Guid id, CancellationToken cancellationToken = default)
        => await _plans.GetPlanApplicationsAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);

    /// <summary>
    /// Replaces the draft's applications and features with the request, in its order. Extra prices of features that are
    /// removed, or no longer sell extras, are removed from the prices too. Locked once the plan is published.
    /// </summary>
    public async Task<PlanApplicationsDto> SavePlanApplications(Guid id, SavePlanApplicationsRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = false }) ?? throw new NotFoundException("Plan", id);
        if (request.Version != null && request.Version != plan.Version)
            throw ChangedByAnotherAdminError();
        var version = plan.Versions.Single();
        if (version.Status != BillingPlanVersionStatus.Draft)
            throw ApplicationsStepError($"{plan.Name} is published, so its applications and features can't change. A new version will allow it.");

        var catalog = (await _plans.GetApplicationsWithFeaturesAsync(cancellationToken)).ToDictionary(application => application.Id);
        ValidateApplications(request, catalog);

        for (var index = 0; index < request.Applications.Count; index++)
        {
            var wanted = request.Applications[index];
            var planApplication = version.Applications.FirstOrDefault(existing => existing.ApplicationId == wanted.ApplicationId);
            if (planApplication == null)
            {
                planApplication = new BillingPlanApplication { ApplicationId = wanted.ApplicationId };
                version.Applications.Add(planApplication);
            }
            planApplication.SortOrder = index;
            SavePlanFeatures(planApplication, wanted.Features, version);
        }

        foreach (var removed in version.Applications.Where(existing => request.Applications.All(wanted => wanted.ApplicationId != existing.ApplicationId)).ToList())
        {
            RemoveExtraPrices(version, removed.Features.Select(feature => feature.Id));
            version.Applications.Remove(removed);
        }

        plan.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        if (await _plans.SavePlanAsync(plan, isNew: false, request.Version, cancellationToken) == PlanSaveResult.ChangedByAnotherAdmin)
            throw ChangedByAnotherAdminError();

        return await GetPlanApplications(id, cancellationToken);
    }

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
        var ids = planFeatureIds.ToHashSet();
        foreach (var price in version.Prices)
            price.FeatureExtras.RemoveAll(extra => ids.Contains(extra.BillingPlanFeatureId));
    }

    private static void ValidateApplications(SavePlanApplicationsRequest request, Dictionary<Guid, PlanCatalogApplicationDto> catalog)
    {
        if (request.Applications.Select(application => application.ApplicationId).Distinct().Count() != request.Applications.Count)
            throw ApplicationsStepError("Each application can be in the plan only once.");

        foreach (var wanted in request.Applications)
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
                if (wantedFeature.IsEnabled)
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
        => new(message, key: nameof(SavePlanApplicationsRequest.Applications));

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
        => new("Someone else changed this plan. Reload it and try again.", key: nameof(SavePlanRequest.Version));

    private static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };
}
