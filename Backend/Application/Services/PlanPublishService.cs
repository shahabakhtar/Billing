using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Puts a finished draft on sale, now or at a scheduled time, and switches a published plan off and on. A completeness
/// check lists every problem at once; publishing makes the version Published and the plan active, and can't be undone.
/// </summary>
public sealed class PlanPublishService
{
    public const string BasicsStep = "Basics";
    public const string ApplicationsStep = "Applications";
    public const string PricesStep = "Prices";
    public const int MaxReasonLength = 500;
    private const string SwitchedOff = "Plan switched off";

    private readonly IPlanRepository _plans;
    private readonly PlanService _planService;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPaymentRepository _payments;
    private readonly IOrganizationRepository _organizations;
    private readonly IEmailService _emails;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public PlanPublishService(
        IPlanRepository plans, PlanService planService, ISubscriptionRepository subscriptions, IPaymentRepository payments, IOrganizationRepository organizations,
        IEmailService emails, ICurrentUser currentUser, TimeProvider clock)
    {
        _plans = plans;
        _planService = planService;
        _subscriptions = subscriptions;
        _payments = payments;
        _organizations = organizations;
        _emails = emails;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<PlanPublishCheckDto> GetPublishCheck(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true }) ?? throw new NotFoundException("Plan", id);
        return await CheckPlan(plan, cancellationToken);
    }

    public async Task<PlanDetailsDto> Publish(Guid id, PublishPlanRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await GetDraftToChangeAsync(id, request.RowVersion, cancellationToken);
        var check = await CheckPlan(plan, cancellationToken);
        ThrowIfProblems(check);

        MarkPublished(plan);
        await SaveAsync(plan, request.RowVersion, cancellationToken);
        return await _planService.Get(id, cancellationToken);
    }

    public async Task<PlanPublishCheckDto> SchedulePublish(Guid id, SchedulePlanPublishRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await GetDraftToChangeAsync(id, request.RowVersion, cancellationToken);
        var publishAt = DateTime.SpecifyKind(request.PublishAt, DateTimeKind.Utc);
        var now = Now();
        if (publishAt <= now)
            throw PublishError("Choose a time in the future.");
        if (publishAt > now.AddYears(1))
            throw PublishError("Choose a time no more than a year from now.");
        ThrowIfProblems(await CheckPlan(plan, cancellationToken));

        var version = plan.Versions.Single();
        version.PublishScheduledAt = publishAt;
        version.PublishScheduledBy = _currentUser.UserId ?? throw new UnauthorizedException();
        version.PublishFailedReason = null;
        await SaveAsync(plan, request.RowVersion, cancellationToken);
        return await GetPublishCheck(id, cancellationToken);
    }

    public async Task<PlanPublishCheckDto> CancelScheduledPublish(Guid id, uint? expectedVersion, CancellationToken cancellationToken = default)
    {
        var plan = await GetDraftToChangeAsync(id, expectedVersion, cancellationToken);
        var version = plan.Versions.Single();
        if (version.PublishScheduledAt != null)
        {
            version.PublishScheduledAt = null;
            version.PublishScheduledBy = null;
            await SaveAsync(plan, expectedVersion, cancellationToken);
        }
        return await GetPublishCheck(id, cancellationToken);
    }

    /// <summary>
    /// Used by the background job (PlanPublishScheduleWorker). Publishes each draft whose scheduled time has passed, after
    /// checking it again. A plan that fails stays a draft: the schedule is cleared, the reason saved and the admin who
    /// scheduled it emailed. Returns how many plans were published.
    /// </summary>
    public async Task<int> PublishScheduledPlans(CancellationToken cancellationToken = default)
    {
        var published = 0;
        foreach (var id in await _plans.GetPlanIdsDueToPublishAsync(Now(), cancellationToken))
        {
            var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = false });
            var version = plan?.Versions.SingleOrDefault();
            if (plan == null || version == null || version.Status != BillingPlanVersionStatus.Draft || version.PublishScheduledAt == null)
                continue;

            var check = await CheckPlan(plan, cancellationToken);
            if (check.CanPublish)
            {
                MarkPublished(plan);
            }
            else
            {
                var problems = check.Problems.Select(problem => problem.Message).ToList();
                var reason = string.Join("\n", problems);
                version.PublishFailedReason = reason.Length > 2000 ? reason[..2000] : reason;
                var admin = await _plans.GetAdminContactAsync(version.PublishScheduledBy!.Value, cancellationToken);
                if (admin != null)
                    await _emails.QueueAsync(admin.Email, admin.FullName,
                        new PlanPublishFailedEmail(admin.FirstName, plan.Name, version.PublishScheduledAt.Value, problems));
                version.PublishScheduledAt = null;
                version.PublishScheduledBy = null;
                plan.UpdatedAt = Now();
            }

            // An admin who changed the plan in the same moment wins; the job sees it again on its next run if still due.
            if (await _plans.SavePlanAsync(plan, isNew: false, expectedVersion: null, cancellationToken) == PlanSaveResult.Saved && check.CanPublish)
                published++;
        }
        return published;
    }

    public async Task<PlanSwitchOffImpactDto> GetSwitchOffImpact(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetPlanToEditAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        ThrowIfNotPublished(plan);
        var subscriptions = await _subscriptions.GetListBySpec(CurrentSubscriptionsOnPlan(id, tracked: false));
        return CountSwitchOff(subscriptions, await PendingPaymentsAsync(subscriptions, tracked: false));
    }

    /// <summary>
    /// Takes the plan off sale and, in one save: ends trials (the organization can trial again), voids unpaid plan
    /// invoices and suspends their subscriptions, voids unpaid Extras invoices, stops paid subscriptions from renewing
    /// and fails pending payments on the invoices it voids or cancels. Switching back on changes none of this.
    /// </summary>
    public async Task<PlanSwitchOffImpactDto> SwitchOff(Guid id, SwitchPlanOffRequest request, CancellationToken cancellationToken = default)
    {
        var reasonText = (request.Reason ?? string.Empty).Trim();
        if (reasonText.Length == 0)
            throw new UserVisibleException("Enter why the plan is being switched off.", key: nameof(SwitchPlanOffRequest.Reason));
        if (reasonText.Length > MaxReasonLength)
            throw new UserVisibleException($"Keep the reason to {MaxReasonLength} characters.", key: nameof(SwitchPlanOffRequest.Reason));

        var plan = await _plans.GetPlanToEditAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);
        if (request.RowVersion != null && request.RowVersion != plan.Version)
            throw ChangedByAnotherAdminError();
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        ThrowIfNotPublished(plan);
        if (!plan.IsActive)
            throw PublishError($"{plan.Name} is already switched off.");

        var adminId = _currentUser.UserId ?? throw new UnauthorizedException();
        var now = Now();
        var reason = $"{SwitchedOff}: {reasonText}";
        var subscriptions = await _subscriptions.GetListBySpec(CurrentSubscriptionsOnPlan(id, tracked: true));
        var payments = await PendingPaymentsAsync(subscriptions, tracked: true);
        var impact = CountSwitchOff(subscriptions, payments);
        var trialOrganizationIds = subscriptions
            .Where(subscription => subscription.Status == SubscriptionStatus.Trialing).Select(subscription => subscription.TenantId).ToList();
        var organizations = trialOrganizationIds.Count == 0
            ? []
            : (await _organizations.GetListBySpec(new OrganizationSpecification { Ids = trialOrganizationIds, AsNoTracking = false }))
                .ToDictionary(organization => organization.Id);

        foreach (var subscription in subscriptions)
        {
            foreach (var invoice in subscription.Invoices)
            {
                if (subscription.Status == SubscriptionStatus.Trialing && invoice.Kind == InvoiceKind.First)
                {
                    invoice.Status = InvoiceStatus.Cancelled;
                    invoice.CancelledAt = now;
                    invoice.CancelledBy = adminId;
                }
                else
                {
                    invoice.Status = InvoiceStatus.Voided;
                    invoice.VoidedAt = now;
                    invoice.VoidedBy = adminId;
                }
                invoice.StatusReason = reason;
            }

            switch (Outcome(subscription))
            {
                case SwitchOffOutcome.TrialEnded:
                    subscription.Status = SubscriptionStatus.Canceled;
                    subscription.CanceledAt = now;
                    End(subscription);
                    if (organizations.TryGetValue(subscription.TenantId, out var organization))
                    {
                        organization.TrialUsedAt = null;
                        organization.UpdatedAt = now;
                    }
                    break;
                case SwitchOffOutcome.Suspended:
                    subscription.Status = SubscriptionStatus.Suspended;
                    subscription.SuspendedAt = now;
                    End(subscription);
                    break;
                case SwitchOffOutcome.NotRenewing:
                    subscription.RenewalStoppedAt ??= now;
                    subscription.RenewalStoppedReason ??= reason;
                    subscription.UpdatedAt = now;
                    break;
            }
        }

        foreach (var payment in payments)
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = reason;
        }

        plan.IsActive = false;
        await SaveAsync(plan, request.RowVersion, cancellationToken);
        return impact;

        void End(TenantSubscription subscription)
        {
            subscription.IsCurrent = false;
            subscription.EndedAt = now;
            subscription.StatusReason = reason;
            subscription.UpdatedAt = now;
        }
    }

    /// <summary>Puts a switched-off plan back on sale after the publish check. Nothing done when it was switched off is undone.</summary>
    public async Task<PlanDetailsDto> SwitchOn(Guid id, PublishPlanRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = false })
            ?? throw new NotFoundException("Plan", id);
        if (request.RowVersion != null && request.RowVersion != plan.Version)
            throw ChangedByAnotherAdminError();
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        ThrowIfNotPublished(plan);
        if (!plan.IsActive)
        {
            ThrowIfProblems(await CheckPlan(plan, cancellationToken));
            plan.IsActive = true;
            await SaveAsync(plan, request.RowVersion, cancellationToken);
        }
        return await _planService.Get(id, cancellationToken);
    }

    private enum SwitchOffOutcome
    {
        TrialEnded,
        Suspended,
        NotRenewing
    }

    // Trialing ends the trial; a subscription waiting for its plan invoice is suspended; any other runs to its cycle end.
    private static SwitchOffOutcome Outcome(TenantSubscription subscription) => subscription.Status switch
    {
        SubscriptionStatus.Trialing => SwitchOffOutcome.TrialEnded,
        SubscriptionStatus.Grace or SubscriptionStatus.PastDue or SubscriptionStatus.Pending => SwitchOffOutcome.Suspended,
        _ => SwitchOffOutcome.NotRenewing
    };

    private static PlanSwitchOffImpactDto CountSwitchOff(List<TenantSubscription> subscriptions, List<BillingInvoicePayment> payments)
    {
        var impact = new PlanSwitchOffImpactDto { PaymentsFailed = payments.Count };
        foreach (var subscription in subscriptions)
        {
            var outcome = Outcome(subscription);
            switch (outcome)
            {
                case SwitchOffOutcome.TrialEnded:
                    impact.TrialsEnded++;
                    break;
                case SwitchOffOutcome.Suspended:
                    impact.SubscriptionsSuspended++;
                    break;
                default:
                    impact.SubscriptionsNotRenewing++;
                    break;
            }

            foreach (var invoice in subscription.Invoices)
            {
                if (invoice.Kind == InvoiceKind.Extras)
                    impact.ExtrasInvoicesVoided++;
                else if (outcome != SwitchOffOutcome.TrialEnded || invoice.Kind != InvoiceKind.First)
                    impact.PlanInvoicesVoided++;
            }
        }
        return impact;
    }

    private async Task<List<BillingInvoicePayment>> PendingPaymentsAsync(List<TenantSubscription> subscriptions, bool tracked)
    {
        var invoiceIds = subscriptions.SelectMany(subscription => subscription.Invoices).Select(invoice => invoice.Id).ToList();
        return invoiceIds.Count == 0 ? [] : await _payments.GetListBySpec(new PaymentSpecification
            {
                InvoiceIds = invoiceIds,
                Status = PaymentStatus.Pending,
                IgnoreQueryFilters = true,
                AsNoTracking = !tracked
            });
    }

    // Across organizations: switching a plan off acts on every organization on it.
    private static SubscriptionSpecification CurrentSubscriptionsOnPlan(Guid planId, bool tracked) => new()
    {
        PlanId = planId,
        IsCurrent = true,
        IncludeUnpaidInvoices = true,
        IgnoreQueryFilters = true,
        AsNoTracking = !tracked
    };

    private static void ThrowIfNotPublished(BillingPlan plan)
    {
        if (plan.Versions.Single().Status != BillingPlanVersionStatus.Published)
            throw PublishError($"{plan.Name} isn't published yet, so it isn't on sale.");
    }

    private async Task<PlanPublishCheckDto> CheckPlan(BillingPlan plan, CancellationToken cancellationToken)
    {
        var version = plan.Versions.Single();
        var catalog = (await _plans.GetApplicationsWithFeaturesAsync(cancellationToken)).ToDictionary(application => application.Id);
        var regions = (await _plans.GetRegionsForPricesAsync(cancellationToken)).ToDictionary(region => region.Id);
        var problems = new List<PlanPublishIssueDto>();
        var warnings = new List<PlanPublishIssueDto>();

        if (version.Applications.Count == 0)
            problems.Add(Issue(ApplicationsStep, "Add at least one application."));
        foreach (var planApplication in version.Applications.OrderBy(planApplication => planApplication.SortOrder))
        {
            var name = planApplication.Application.Name;
            if (!catalog.TryGetValue(planApplication.ApplicationId, out var application))
            {
                problems.Add(Issue(ApplicationsStep, $"{name} is switched off, so it can't be in a plan on sale. Remove it."));
                continue;
            }
            if (!planApplication.Features.Any(feature => feature.IsEnabled))
                problems.Add(Issue(ApplicationsStep, $"Include at least one feature of {name}."));
            foreach (var mandatory in application.Features.Where(feature => feature.IsMandatory))
            {
                if (!planApplication.Features.Any(feature => feature.ApplicationFeatureId == mandatory.Id && feature.IsEnabled))
                    problems.Add(Issue(ApplicationsStep, $"{mandatory.Name} is required in every plan that includes {name}."));
            }
            var included = planApplication.Features.Where(feature => feature.IsEnabled).Select(feature => feature.ApplicationFeatureId).ToHashSet();
            foreach (var child in application.Features.Where(feature => feature.ParentFeatureId != null && included.Contains(feature.Id)))
            {
                if (!included.Contains(child.ParentFeatureId!.Value))
                {
                    var parent = application.Features.First(feature => feature.Id == child.ParentFeatureId);
                    problems.Add(Issue(ApplicationsStep, $"{child.Name} in {name} needs {parent.Name}. Include it too, or leave {child.Name} out."));
                }
            }
        }

        var defaultRegion = regions.Values.FirstOrDefault(region => region.IsDefault);
        var activePrices = version.Prices.Where(price => price.IsActive).ToList();
        if (defaultRegion == null)
        {
            problems.Add(Issue(PricesStep, "There's no default region. Choose one in Regions."));
        }
        else if (!activePrices.Any(price => price.BillingRegionId == defaultRegion.Id && IsOffered(regions, price)))
        {
            problems.Add(Issue(PricesStep, activePrices.Any(price => price.BillingRegionId == defaultRegion.Id)
                ? $"{defaultRegion.Name} is the default region, but the gateways of its prices are switched off there. Switch one on or add a price for another gateway."
                : $"Add a price in {defaultRegion.Name}, the default region."));
        }

        var extraFeatures = version.Applications
            .OrderBy(planApplication => planApplication.SortOrder)
            .SelectMany(planApplication => planApplication.Features)
            .Where(feature => feature.IsEnabled && !feature.IsUnlimited && feature.MaxAdditionalQuantity > 0)
            .ToList();
        foreach (var price in activePrices.OrderBy(price => price.Region.Name).ThenBy(price => price.Gateway.Name))
        {
            var where = $"{price.Region.Name} + {price.Gateway.Name}";
            foreach (var feature in extraFeatures.Where(feature => price.FeatureExtras.All(extra => extra.BillingPlanFeatureId != feature.Id)))
                problems.Add(Issue(PricesStep, $"Enter the extra {feature.ApplicationFeature.Name} price in {feature.PlanApplication.Application.Name} for {where}."));

            if (!regions.ContainsKey(price.BillingRegionId))
                warnings.Add(Issue(PricesStep, $"{price.Region.Name} is switched off, so its {price.Gateway.Name} price isn't offered. Its countries get the default region's price."));
            else if (!IsOffered(regions, price))
                warnings.Add(Issue(PricesStep, $"{price.Gateway.Name} is switched off in {price.Region.Name}, so this price isn't offered. Customers there pay through another gateway or Cash."));
        }

        var scheduledBy = version.PublishScheduledBy == null ? null : await _plans.GetAdminContactAsync(version.PublishScheduledBy.Value, cancellationToken);
        return new PlanPublishCheckDto
        {
            CanPublish = problems.Count == 0,
            Problems = problems,
            Warnings = warnings,
            PublishScheduledAt = version.PublishScheduledAt,
            PublishScheduledByName = scheduledBy?.FullName,
            PublishFailedReason = version.PublishFailedReason
        };
    }

    // Active region, and the gateway attached and switched on there.
    private static bool IsOffered(Dictionary<Guid, PlanPriceRegionDto> regions, BillingPlanPrice price)
        => regions.TryGetValue(price.BillingRegionId, out var region) && region.Gateways.Any(gateway => gateway.Id == price.BillingGatewayId);

    private async Task<BillingPlan> GetDraftToChangeAsync(Guid id, uint? expectedVersion, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetBySpec(new PlanSpecification { Id = id, IncludeApplications = true, IncludePrices = true, AsNoTracking = false })
            ?? throw new NotFoundException("Plan", id);
        UnrestrictedPlanRules.ThrowIfUnrestricted(plan);
        if (expectedVersion != null && expectedVersion != plan.Version)
            throw ChangedByAnotherAdminError();
        if (plan.Versions.Single().Status != BillingPlanVersionStatus.Draft)
            throw PublishError($"{plan.Name} is already published.");
        return plan;
    }

    private void MarkPublished(BillingPlan plan)
    {
        var now = Now();
        var version = plan.Versions.Single();
        version.Status = BillingPlanVersionStatus.Published;
        version.PublishedAt = now;
        version.PublishScheduledAt = null;
        version.PublishScheduledBy = null;
        version.PublishFailedReason = null;
        plan.IsActive = true;
        plan.UpdatedAt = now;
    }

    private async Task SaveAsync(BillingPlan plan, uint? expectedVersion, CancellationToken cancellationToken)
    {
        // Always set, so the plan row is saved and its concurrency check runs even when only the version row changes.
        plan.UpdatedAt = Now();
        if (await _plans.SavePlanAsync(plan, isNew: false, expectedVersion, cancellationToken) == PlanSaveResult.ChangedByAnotherAdmin)
            throw ChangedByAnotherAdminError();
    }

    private static void ThrowIfProblems(PlanPublishCheckDto check)
    {
        if (!check.CanPublish)
            throw new ModelValidationException(check.Problems.Select(problem => (problem.Step, problem.Message)));
    }

    private static PlanPublishIssueDto Issue(string step, string message) => new() { Step = step, Message = message };

    private DateTime Now() => _clock.GetUtcNow().UtcDateTime;

    private static UserVisibleException PublishError(string message) => new(message, key: "Publish");

    private static UserVisibleException ChangedByAnotherAdminError()
        => new("Someone else changed this plan. Reload it and try again.", key: nameof(SavePlanRequest.RowVersion));
}
