using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Step 4 of the plan stepper: what the plan costs in each region and gateway, and each extra unit. A draft saves all
/// its prices at once; a published plan adds, changes and switches prices one at a time.
/// </summary>
public sealed class PlanPriceService
{
    private readonly IPlanRepository _plans;
    private readonly TimeProvider _clock;

    public PlanPriceService(IPlanRepository plans, TimeProvider clock)
    {
        _plans = plans;
        _clock = clock;
    }

    public async Task<PlanPricesDto> GetPlanPrices(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true }) ?? throw new NotFoundException("Plan", id);
        var regions = await _plans.GetRegionsForPricesAsync(cancellationToken);
        var version = plan.Versions.Single();

        return new PlanPricesDto
        {
            PlanId = plan.Id,
            Status = version.Status,
            IsActive = plan.IsActive,
            Version = plan.Version,
            Regions = regions,
            ExtraFeatures = ExtraFeatures(version)
                .Select(feature => new PlanExtraFeatureDto
                {
                    ApplicationFeatureId = feature.ApplicationFeatureId,
                    ApplicationName = feature.PlanApplication.Application.Name,
                    FeatureName = feature.ApplicationFeature.Name,
                    AdditionalQuantityStep = feature.AdditionalQuantityStep,
                    MaxAdditionalQuantity = feature.MaxAdditionalQuantity
                })
                .ToList(),
            Prices = version.Prices
                .OrderBy(price => price.Region.Name)
                .ThenBy(price => price.Gateway.Name)
                .ThenByDescending(price => price.CreatedAt)
                .Select(price => new PlanPriceDto
                {
                    Id = price.Id,
                    RegionId = price.BillingRegionId,
                    RegionName = price.Region.Name,
                    GatewayId = price.BillingGatewayId,
                    GatewayName = price.Gateway.Name,
                    Currency = price.Currency,
                    Amount = price.Amount,
                    IsActive = price.IsActive,
                    CreatedAt = price.CreatedAt,
                    DeactivatedAt = price.DeactivatedAt,
                    ReplacedPriceId = price.ReplacedPriceId,
                    IsReplaced = version.Prices.Any(newer => newer.ReplacedPriceId == price.Id),
                    Extras = price.FeatureExtras
                        .Select(extra => new PlanPriceExtraDto
                        {
                            ApplicationFeatureId = FeatureOf(version, extra.BillingPlanFeatureId)?.ApplicationFeatureId ?? Guid.Empty,
                            Amount = extra.ExtraUnitAmount
                        })
                        .ToList()
                })
                .ToList()
        };
    }

    /// <summary>Replaces all of a draft's prices with the request. Rows for the same region and gateway are kept and updated.</summary>
    public async Task<PlanPricesDto> SaveDraftPrices(Guid id, SavePlanPricesRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await GetPlanToChangeAsync(id, request.Version, cancellationToken);
        var version = plan.Versions.Single();
        if (version.Status != BillingPlanVersionStatus.Draft)
            throw PricesError($"{plan.Name} is published, so its prices are added, changed and switched one at a time.");

        if (request.Prices.Select(price => (price.RegionId, price.GatewayId)).Distinct().Count() != request.Prices.Count)
            throw PricesError("Each region and gateway can have only one price.");

        var regions = (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);
        var now = Now();
        foreach (var wanted in request.Prices)
        {
            var region = ValidateRegionAndGateway(regions, wanted.RegionId, wanted.GatewayId);
            ValidateAmounts(version, region, wanted.Amount, wanted.Extras);

            var price = version.Prices.FirstOrDefault(existing =>
                existing.BillingRegionId == wanted.RegionId && existing.BillingGatewayId == wanted.GatewayId);
            if (price == null)
            {
                price = new BillingPlanPrice { BillingRegionId = wanted.RegionId, BillingGatewayId = wanted.GatewayId, CreatedAt = now };
                version.Prices.Add(price);
            }

            price.Currency = region.Currency;
            price.Amount = wanted.Amount;
            price.IsActive = true;
            price.DeactivatedAt = null;
            SetExtras(version, price, wanted.Extras);
        }

        foreach (var removed in version.Prices.Where(existing => request.Prices.All(wanted =>
                     wanted.RegionId != existing.BillingRegionId || wanted.GatewayId != existing.BillingGatewayId)).ToList())
            version.Prices.Remove(removed);

        await SaveAsync(plan, request.Version, cancellationToken);
        return await GetPlanPrices(id, cancellationToken);
    }

    public async Task<PlanPricesDto> AddPrice(Guid id, AddPlanPriceRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await GetPlanToChangeAsync(id, request.Version, cancellationToken);
        var version = ThrowIfDraft(plan);
        var regions = (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);
        var region = ValidateRegionAndGateway(regions, request.RegionId, request.GatewayId);
        ThrowIfActivePriceExists(version, region, request.GatewayId, exceptId: null);
        ValidateAmounts(version, region, request.Amount, request.Extras);

        var price = new BillingPlanPrice
        {
            BillingRegionId = request.RegionId,
            BillingGatewayId = request.GatewayId,
            Currency = region.Currency,
            Amount = request.Amount,
            CreatedAt = Now()
        };
        SetExtras(version, price, request.Extras);
        version.Prices.Add(price);

        await SaveAsync(plan, request.Version, cancellationToken);
        return await GetPlanPrices(id, cancellationToken);
    }

    /// <summary>
    /// Saves new amounts as a new row linked to the old one, which is kept and switched off. Running subscriptions keep
    /// their copy and get the new amounts at their next renewal.
    /// </summary>
    public async Task<PlanPricesDto> ChangePrice(Guid id, Guid priceId, ChangePlanPriceRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await GetPlanToChangeAsync(id, request.Version, cancellationToken);
        var version = ThrowIfDraft(plan);
        var old = version.Prices.FirstOrDefault(price => price.Id == priceId) ?? throw new NotFoundException("Price", priceId);
        if (!old.IsActive)
            throw PricesError("Only an active price can be changed. Switch it on first.");

        var regions = (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);
        var region = ValidateRegionAndGateway(regions, old.BillingRegionId, old.BillingGatewayId);
        ValidateAmounts(version, region, request.Amount, request.Extras);

        var replacement = new BillingPlanPrice
        {
            BillingPlanVersionId = version.Id,
            BillingRegionId = old.BillingRegionId,
            BillingGatewayId = old.BillingGatewayId,
            Currency = region.Currency,
            Amount = request.Amount,
            CreatedAt = Now(),
            ReplacedPriceId = old.Id
        };
        SetExtras(version, replacement, request.Extras);

        old.IsActive = false;
        old.DeactivatedAt = replacement.CreatedAt;
        plan.UpdatedAt = replacement.CreatedAt;
        ThrowIfNotSaved(await _plans.ReplacePriceAsync(plan, replacement, request.Version, cancellationToken), plan, region, old.BillingGatewayId);
        return await GetPlanPrices(id, cancellationToken);
    }

    public async Task<PlanPricesDto> SwitchPriceOff(Guid id, Guid priceId, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        var plan = await GetPlanToChangeAsync(id, expectedVersion, cancellationToken);
        var version = ThrowIfDraft(plan);
        var price = version.Prices.FirstOrDefault(existing => existing.Id == priceId) ?? throw new NotFoundException("Price", priceId);
        if (price.IsActive)
        {
            price.IsActive = false;
            price.DeactivatedAt = Now();
            await SaveAsync(plan, expectedVersion, cancellationToken);
        }
        return await GetPlanPrices(id, cancellationToken);
    }

    public async Task<PlanPricesDto> SwitchPriceOn(Guid id, Guid priceId, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        var plan = await GetPlanToChangeAsync(id, expectedVersion, cancellationToken);
        var version = ThrowIfDraft(plan);
        var price = version.Prices.FirstOrDefault(existing => existing.Id == priceId) ?? throw new NotFoundException("Price", priceId);
        if (price.IsActive)
            return await GetPlanPrices(id, cancellationToken);
        if (version.Prices.Any(newer => newer.ReplacedPriceId == price.Id))
            throw PricesError("A newer price replaced this one, so it can't be switched on. Change the newer price instead.");

        var regions = (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);
        var region = ValidateRegionAndGateway(regions, price.BillingRegionId, price.BillingGatewayId);
        ThrowIfActivePriceExists(version, region, price.BillingGatewayId, exceptId: price.Id);

        price.IsActive = true;
        price.DeactivatedAt = null;
        await SaveAsync(plan, expectedVersion, cancellationToken);
        return await GetPlanPrices(id, cancellationToken);
    }

    public async Task<PlanPriceSwitchOffImpactDto> GetSwitchOffImpact(Guid id, Guid priceId, CancellationToken cancellationToken = default)
        => await _plans.GetPriceSwitchOffImpactAsync(id, priceId, cancellationToken) ?? throw new NotFoundException("Price", priceId);

    private async Task<BillingPlan> GetPlanToChangeAsync(Guid id, uint? expectedVersion, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = false }) ?? throw new NotFoundException("Plan", id);
        if (expectedVersion != null && expectedVersion != plan.Version)
            throw ChangedByAnotherAdminError();
        return plan;
    }

    private static BillingPlanVersion ThrowIfDraft(BillingPlan plan)
    {
        var version = plan.Versions.Single();
        if (version.Status == BillingPlanVersionStatus.Draft)
            throw PricesError($"{plan.Name} is a draft, so its prices are saved together in the prices step.");
        return version;
    }

    private async Task SaveAsync(BillingPlan plan, uint? expectedVersion, CancellationToken cancellationToken)
    {
        // Always set, so the plan row is saved and its concurrency check runs even when only price rows change.
        plan.UpdatedAt = Now();
        ThrowIfNotSaved(await _plans.SavePlanAsync(plan, isNew: false, expectedVersion, cancellationToken), plan, region: null, gatewayId: null);
    }

    private static void ThrowIfNotSaved(PlanSaveResult result, BillingPlan plan, PlanPriceRegionDto? region, Guid? gatewayId)
    {
        switch (result)
        {
            case PlanSaveResult.ChangedByAnotherAdmin:
                throw ChangedByAnotherAdminError();
            case PlanSaveResult.PriceAlreadyExists:
                throw PricesError(region == null
                    ? $"Another admin just added a price for the same region and gateway to {plan.Name}. Reload it and try again."
                    : $"{region.Name} already has an active price for {GatewayName(region, gatewayId)}. Reload it and try again.");
        }
    }

    private static PlanPriceRegionDto ValidateRegionAndGateway(Dictionary<Guid, PlanPriceRegionDto> regions, Guid regionId, Guid gatewayId)
    {
        if (!regions.TryGetValue(regionId, out var region))
            throw PricesError("Choose an active region from the list.");
        if (region.Gateways.All(gateway => gateway.Id != gatewayId))
            throw PricesError($"Choose a gateway that is attached to {region.Name} and switched on there.");
        return region;
    }

    private static void ThrowIfActivePriceExists(BillingPlanVersion version, PlanPriceRegionDto region, Guid gatewayId, Guid? exceptId)
    {
        if (version.Prices.Any(price => price.IsActive && price.Id != exceptId
                && price.BillingRegionId == region.Id && price.BillingGatewayId == gatewayId))
            throw PricesError($"{region.Name} already has an active price for {GatewayName(region, gatewayId)}. Change that price instead.");
    }

    private static void ValidateAmounts(BillingPlanVersion version, PlanPriceRegionDto region, decimal amount, List<SavePlanPriceExtraRequest> extras)
    {
        var where = region.Name;
        ValidateAmount(amount, region.Currency, $"The price in {where}");

        if (extras.Select(extra => extra.ApplicationFeatureId).Distinct().Count() != extras.Count)
            throw PricesError($"Each feature can have only one extra price in {where}.");

        var needed = ExtraFeatures(version).ToDictionary(feature => feature.ApplicationFeatureId);
        foreach (var extra in extras)
        {
            if (!needed.TryGetValue(extra.ApplicationFeatureId, out var feature))
                throw PricesError($"Only features that sell extras in this plan can have an extra price ({where}).");
            ValidateAmount(extra.Amount, region.Currency, $"The extra {feature.ApplicationFeature.Name} price in {where}");
        }

        var missing = needed.Values.FirstOrDefault(feature => extras.All(extra => extra.ApplicationFeatureId != feature.ApplicationFeatureId));
        if (missing != null)
            throw PricesError($"Enter the price of one extra {missing.ApplicationFeature.Name} in {missing.PlanApplication.Application.Name} for {where}.");
    }

    private static void ValidateAmount(decimal amount, Currency currency, string label)
    {
        if (amount < 0)
            throw PricesError($"{label} must be 0 or more.");
        if (CurrencyRules.Round(amount, currency) != amount)
        {
            var decimals = CurrencyRules.Decimals(currency);
            throw PricesError(decimals == 0
                ? $"{label} must be a whole amount in {currency}."
                : $"{label} can have at most {decimals} decimal places in {currency}.");
        }
    }

    // The request was validated, so every extra matches a feature that sells extras.
    private static void SetExtras(BillingPlanVersion version, BillingPlanPrice price, List<SavePlanPriceExtraRequest> wanted)
    {
        var features = ExtraFeatures(version).ToDictionary(feature => feature.ApplicationFeatureId);
        foreach (var extra in wanted)
        {
            var feature = features[extra.ApplicationFeatureId];
            var existing = price.FeatureExtras.FirstOrDefault(row => row.BillingPlanFeatureId == feature.Id);
            if (existing == null)
                price.FeatureExtras.Add(new BillingPlanPriceFeatureExtra { BillingPlanFeatureId = feature.Id, ExtraUnitAmount = extra.Amount });
            else
                existing.ExtraUnitAmount = extra.Amount;
        }

        var keep = wanted.Select(extra => features[extra.ApplicationFeatureId].Id).ToHashSet();
        price.FeatureExtras.RemoveAll(row => !keep.Contains(row.BillingPlanFeatureId));
    }

    private static IEnumerable<BillingPlanFeature> ExtraFeatures(BillingPlanVersion version)
        => version.Applications
            .OrderBy(planApplication => planApplication.SortOrder)
            .SelectMany(planApplication => planApplication.Features
                .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                .Where(feature => feature.IsEnabled && !feature.IsUnlimited && feature.MaxAdditionalQuantity > 0));

    private static BillingPlanFeature? FeatureOf(BillingPlanVersion version, Guid planFeatureId)
        => version.Applications.SelectMany(planApplication => planApplication.Features).FirstOrDefault(feature => feature.Id == planFeatureId);

    private static string GatewayName(PlanPriceRegionDto region, Guid? gatewayId)
        => region.Gateways.FirstOrDefault(gateway => gateway.Id == gatewayId)?.Name ?? "this gateway";

    private DateTime Now() => _clock.GetUtcNow().UtcDateTime;

    private static UserVisibleException PricesError(string message) => new(message, key: "Prices");

    private static UserVisibleException ChangedByAnotherAdminError()
        => new("Someone else changed this plan. Reload it and try again.", key: "Version");
}
