using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Config;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Services;

/// <summary>
/// Gives an organization a subscription outside of signing it up: restarting one that was cancelled, or changing plan
/// while one is running. Restarting is an ordinary first invoice. Changing plan cancels the current subscription at
/// once (reason: plan changed) and creates the new one as current, Pending; an old Active subscription's unused days
/// are discounted off the new invoice, forfeited past that. A Pending subscription can't be changed — it must be
/// cancelled first (see "Changing plan" in the roadmap).
/// </summary>
public sealed class ChoosePlanService
{
    public const int MaxReasonLength = 1000;
    public const string PendingMessage = "This organization already has a subscription waiting to be paid. Cancel it before choosing a plan.";
    public const string ChangedMessage = "This organization changed while you were choosing a plan. Reload and try again.";
    public const string UsageUnavailableMessage = "Company Suits did not answer, so its usage can't be checked. Try again in a moment.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly TimeProvider _clock;
    private readonly IEmailService _emails;
    private readonly AdminPortalConfig _portal;
    private readonly ISuitesClient _suites;
    private readonly ILogger<ChoosePlanService> _logger;

    public ChoosePlanService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IPlanRepository plans,
        IApplicationRepository applications, IRegionRepository regions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, ICurrentUser currentUser, IUserRepository users, TimeProvider clock, IEmailService emails,
        IOptions<AdminPortalConfig> portal, ISuitesClient suites, ILogger<ChoosePlanService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _invoices = invoices;
        _company = company;
        _currentUser = currentUser;
        _users = users;
        _clock = clock;
        _emails = emails;
        _portal = portal.Value;
        _suites = suites;
        _logger = logger;
    }

    public async Task<FitCheckResultDto> CheckFit(Guid organizationId, FitCheckRequest request, CancellationToken cancellationToken = default)
    {
        var organization = await LoadOrganizationAsync(organizationId);
        var region = await LoadRegionAsync(organization, cancellationToken);
        var plan = await LoadPlanAsync(request.PlanId, region.Id);
        var version = plan.Versions.Single(item => item.IsCurrent);
        var applications = await LoadApplicationsAsync(version);

        return new FitCheckResultDto
        {
            Errors = await FindFitProblemsAsync(organization, version, applications, request.Extras, cancellationToken)
        };
    }

    public async Task<UnusedAmountPreviewDto> PreviewUnusedAmount(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var current = await LoadCurrentSubscriptionAsync(organizationId);
        if (current is not { Status: SubscriptionStatus.Active })
            return new UnusedAmountPreviewDto();

        var today = BillingPeriod.Today(_clock);
        var components = await LoadCreditComponentsAsync(organizationId, current);
        var lines = components
            .Select(component => BuildLine(component, today))
            .ToList();

        return new UnusedAmountPreviewDto
        {
            Currency = current.PlanPrice?.Currency,
            Total = Math.Round(lines.Sum(line => line.Credit), 2),
            Lines = lines
        };
    }

    public async Task<ChoosePlanResultDto> Choose(Guid organizationId, ChoosePlanRequest request, CancellationToken cancellationToken = default)
    {
        var reason = CheckReason(request.Reason);
        var organization = await LoadOrganizationAsync(organizationId);
        var current = await LoadCurrentSubscriptionAsync(organizationId);
        if (current is { Status: SubscriptionStatus.Pending })
            throw new UserVisibleException(PendingMessage, showToast: true);

        var countryCode = organization.Detail!.CountryCode;
        var region = await LoadRegionAsync(organization, cancellationToken);
        var plan = await LoadPlanAsync(request.PlanId, region.Id);
        var version = plan.Versions.Single(item => item.IsCurrent);
        var polarPrice = BillingPricing.PolarPrice(version, region.Id);
        var price = (polarPrice ?? BillingPricing.CashPrice(version, region.Id))!;
        var applications = await LoadApplicationsAsync(version);

        // Checked again here, because the usage may have changed since the page showed its answer.
        var problems = await FindFitProblemsAsync(organization, version, applications, request.Extras, cancellationToken);
        if (problems.Count > 0)
            throw new UserVisibleException(string.Join(" ", problems));

        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);

        (decimal Amount, string Description)? credit = null;
        if (current is { Status: SubscriptionStatus.Active })
        {
            var components = await LoadCreditComponentsAsync(organizationId, current);
            var amount = Math.Round(components.Sum(component => PlanChangeCredit.ForLine(component.NetAmount, component.Start, component.End, today, component.PricedDays)), 2);
            if (amount > 0)
                credit = (amount, $"Unused days on {current.BillingPlanVersion.Plan.Name}");
        }

        // No current subscription at all, because a cancelled one is never current: an ordinary restart.
        // Otherwise the current one (Trialing, Active or Grace) is cancelled below and this one takes its place.
        var built = FirstSubscription.Build(organizationId, countryCode, plan, version, price, applications, request.Extras, parties, now,
            allowTrial: false, isCurrent: true, kind: current == null ? InvoiceKind.First : InvoiceKind.PlanChange, credit: credit);

        var change = new TenantSubscriptionChange
        {
            Id = Guid.NewGuid(),
            TenantId = organizationId,
            FromSubscriptionId = current?.Id,
            ToSubscriptionId = built.Subscription.Id,
            TargetPlanVersionId = version.Id,
            TargetPlanPriceId = price.Id,
            BillingInvoiceId = built.Invoice.Id,
            CreditAmount = credit?.Amount ?? 0,
            Currency = price.Currency,
            ChangedByAdmin = true,
            ChangedBy = _currentUser.UserId ?? throw new UnauthorizedAccessException(),
            Reason = reason,
            CreatedAt = now
        };

        // The old subscription is cancelled and saved first, so the two never hold IsCurrent at once
        // (the database allows only one): EF Core does not guarantee an update runs before an insert.
        using var transaction = _invoices.BeginTransaction();
        if (current != null)
        {
            current.CancelWithOpenInvoicesAndExtras(SubscriptionCancellationReason.PlanChanged, "Plan changed", now);
            if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
                throw new UserVisibleException(ChangedMessage, showToast: true);
        }
        built.Invoice.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        _subscriptions.TrackNew([built.Subscription, built.Invoice, change]);
        if (owner != null)
            await QueuePlanChangeEmail(owner, organization.Name, built.Subscription, built.Invoice, company,
                isRestart: current == null, isPaidOnline: polarPrice != null);
        if (!string.IsNullOrWhiteSpace(company?.Email))
            await QueueTeamEmail(organization, current, built.Subscription, built.Invoice, company, reason, price.Gateway.Name, cancellationToken);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            throw new UserVisibleException(ChangedMessage, showToast: true);
        await transaction.CommitAsync(cancellationToken);

        return new ChoosePlanResultDto
        {
            SubscriptionId = built.Subscription.Id,
            SubscriptionStatus = built.Subscription.Status,
            IsCurrent = built.Subscription.IsCurrent,
            InvoiceId = built.Invoice.Id,
            InvoiceNumber = built.Invoice.Number,
            InvoiceKind = built.Invoice.Kind,
            InvoiceStatus = built.Invoice.Status,
            Currency = built.Invoice.Currency,
            InvoiceTotal = built.Invoice.Total,
            DueOn = built.Invoice.DueOn
        };
    }

    #region Private helpers

    private async Task<Organization> LoadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private async Task<RegionOptionDto> LoadRegionAsync(Organization organization, CancellationToken cancellationToken)
        => await _regions.GetRegionForCountryAsync(organization.Detail!.CountryCode, cancellationToken)
            ?? throw new UserVisibleException("There is no default region yet. Add a region before choosing a plan.", showToast: true);

    private async Task<BillingPlan> LoadPlanAsync(Guid planId, Guid regionId)
        => await _plans.GetBySpec(new PlanSpecification
        {
            Id = planId,
            AnyPriceRegionId = regionId,
            IncludeApplications = true,
            IncludeActivePricesInRegionId = regionId
        }) ?? throw new UserVisibleException(
            "This plan can't be given to this organization: it isn't on sale or has no active price in its region.",
            key: nameof(ChoosePlanRequest.PlanId));

    private async Task<List<ProductApplication>> LoadApplicationsAsync(BillingPlanVersion version)
    {
        var applicationIds = version.Applications.Select(item => item.ApplicationId).ToList();
        return await _applications.GetListBySpec(new ApplicationSpecification { Ids = applicationIds, IncludeFeatures = true });
    }

    // Only Company Suits reports usage for now. Without it in the plan, or without a linked organization, there is nothing to check.
    private async Task<List<string>> FindFitProblemsAsync(
        Organization organization, BillingPlanVersion version, IReadOnlyCollection<ProductApplication> applications,
        IReadOnlyCollection<OrganizationExtraRequest> extras, CancellationToken cancellationToken)
    {
        var suites = applications.FirstOrDefault(application => application.Id == Applications.SuitesId);
        var link = organization.Applications.FirstOrDefault(item => item.ApplicationId == Applications.SuitesId);
        if (suites == null || link == null)
            return [];

        var usage = await GetSuitesUsageAsync(link.ExternalOrganizationId, cancellationToken);
        return UsageExtras.FindProblems(version, suites, usage, extras);
    }

    private async Task<IReadOnlyDictionary<string, int>> GetSuitesUsageAsync(string suitesOrganizationId, CancellationToken cancellationToken)
    {
        try
        {
            return await _suites.GetUsageAsync(suitesOrganizationId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Reading the usage of Company Suits organization {SuitesOrganizationId} failed.", suitesOrganizationId);
            throw new UserVisibleException(UsageUnavailableMessage);
        }
    }

    // PricedDays is set only for an extra bought mid-period: the days it was charged for, which its paid window can fall short of.
    private sealed record CreditComponent(string Description, BillingInvoice Invoice, decimal NetAmount, DateOnly Start, DateOnly End, int? PricedDays = null);

    /// <summary>
    /// The plan and each active extra, with the amount they're actually credited from: their own charged amount,
    /// scaled down by whatever share of their own funding invoice was itself already covered by a credit (a chained
    /// plan change otherwise hands back money that was never paid — see "Changing plan" in the roadmap).
    /// </summary>
    private async Task<List<CreditComponent>> LoadCreditComponentsAsync(Guid organizationId, TenantSubscription current)
    {
        var invoices = await _invoices.GetListBySpec(new InvoiceSpecification
        {
            TenantId = organizationId,
            TenantSubscriptionId = current.Id,
            Statuses = [InvoiceStatus.Paid],
            IncludeLines = true,
            IgnoreQueryFilters = true
        });
        var invoicesById = invoices.ToDictionary(invoice => invoice.Id);

        var components = new List<CreditComponent>();
        // The plan is paid for only by a First, Renewal or PlanChange invoice, never by an Extras one; the most
        // recent of those is the one funding the current period, whatever its own stored dates say.
        var planInvoice = invoices
            .Where(invoice => invoice.Kind is InvoiceKind.First or InvoiceKind.Renewal or InvoiceKind.PlanChange)
            .OrderByDescending(invoice => invoice.IssuedAt)
            .FirstOrDefault();
        if (planInvoice != null)
            components.Add(new CreditComponent($"{current.BillingPlanVersion.Plan.Name} plan", planInvoice,
                current.PlanPrice!.Amount * DiscountScale(planInvoice), current.CurrentPeriodStart, current.CurrentPeriodEnd));

        foreach (var extra in current.FeatureAdjustments.Where(adjustment => adjustment.Status == FeatureAdjustmentStatus.Active))
        {
            if (extra.BillingInvoiceId == null || !invoicesById.TryGetValue(extra.BillingInvoiceId.Value, out var invoice))
                continue;
            var start = DateOnly.FromDateTime(extra.EffectiveFrom);
            var end = DateOnly.FromDateTime(extra.EffectiveTo ?? current.CurrentPeriodEnd.ToDateTime(TimeOnly.MinValue));
            var description = $"{extra.ApplicationFeature.Application.Name}, extra {SubscriptionPlanCopy.ExtraLabel(extra.ApplicationFeature)}";
            var pricedDays = invoice.Kind == InvoiceKind.Extras ? extra.RemainingDays : (int?)null;
            components.Add(new CreditComponent(description, invoice, extra.ChargedAmount * DiscountScale(invoice), start, end, pricedDays));
        }
        return components;
    }

    /// <summary>
    /// The share of an invoice's Plan and ExtraUnits lines that was actually paid, after any Credit line on it.
    /// A Manual line is excluded on both sides: it isn't part of the plan/extras credit mechanism, so it neither
    /// dilutes nor benefits from this.
    /// </summary>
    private static decimal DiscountScale(BillingInvoice invoice)
    {
        var core = invoice.Lines.Where(line => line.LineType is InvoiceLineType.Plan or InvoiceLineType.ExtraUnits).Sum(line => line.LineTotal);
        if (core <= 0)
            return 1m;
        var creditTotal = -invoice.Lines.Where(line => line.LineType == InvoiceLineType.Credit).Sum(line => line.LineTotal);
        return Math.Clamp((core - creditTotal) / core, 0m, 1m);
    }

    private static UnusedAmountLineDto BuildLine(CreditComponent component, DateOnly today)
        => new()
        {
            Description = component.Description,
            InvoiceNumber = component.Invoice.Number,
            InvoiceKind = component.Invoice.Kind,
            PeriodStart = component.Start,
            PeriodLastDay = BillingPeriod.LastDay(component.End),
            Amount = component.NetAmount,
            RemainingDays = BillingPeriod.DaysLeft(component.Start, component.End, today),
            PeriodDays = component.PricedDays ?? BillingPeriod.DaysInPeriod(component.Start, component.End),
            Credit = PlanChangeCredit.ForLine(component.NetAmount, component.Start, component.End, today, component.PricedDays)
        };

    private Task<TenantSubscription?> LoadCurrentSubscriptionAsync(Guid organizationId) => _subscriptions.GetBySpec(new SubscriptionSpecification
    {
        TenantIds = [organizationId],
        IsCurrent = true,
        IgnoreQueryFilters = true,
        IncludePlanCopy = true,
        IncludeUnpaidInvoices = true,
        AsNoTracking = false
    });

    // Must run before the save, so the email is stored together with the plan change.
    private Task QueuePlanChangeEmail(
        User owner, string organizationName, TenantSubscription subscription, 
        BillingInvoice invoice, CompanyProfile? company,
        bool isRestart, bool isPaidOnline)
    {
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        var details = PlanChangeDetails.From(owner.FirstName ?? string.Empty, organizationName, subscription, invoice,
            new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address));
        var payLink = isPaidOnline ? _portal.PayLink(invoice.Id) : null;

        if (isRestart)
            return _emails.QueueAsync(owner.Email, owner.FullName, new SubscriptionRestartedEmail(details, payLink), invoice.Id);
        if (details.IsPaid)
            return _emails.QueueAsync(owner.Email, owner.FullName, new PlanChangedEmail(details), invoice.Id);
        if (payLink != null)
            return _emails.QueueAsync(owner.Email, owner.FullName, new PlanChangedPayOnlineEmail(details, payLink), invoice.Id);
        return _emails.QueueAsync(owner.Email, owner.FullName, new PlanChangedPayCashEmail(details), invoice.Id);
    }

    // Not attached to the invoice: the customer's email is the one that carries it.
    private async Task QueueTeamEmail(
        Organization organization, TenantSubscription? current, TenantSubscription subscription, BillingInvoice invoice,
        CompanyProfile company, string reason, string paymentMethod, CancellationToken cancellationToken)
    {
        var changedBy = _currentUser.UserId is { } userId
            ? await _users.GetBySpec(new UserSpecification { Id = userId, IgnoreQueryFilters = true }, user => user.FirstName + " " + user.LastName)
            : null;
        var details = PlanChangeDetails.From(string.Empty, organization.Name, subscription, invoice,
            new WelcomeEmailCompany(company.Name, company.Email, company.PhoneNumber, string.Empty));
        var email = new PlanChangeTeamEmail(
            details,
            current?.BillingPlanVersion.Plan.Name,
            string.IsNullOrWhiteSpace(changedBy) ? "An admin" : changedBy.Trim(),
            reason,
            paymentMethod,
            _portal.OrganizationLink(organization.Id));
        await _emails.QueueAsync(company.Email, company.Name, email);
    }

    private static string CheckReason(string? reason)
    {
        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw Refuse("Reason", "Give a reason.");
        if (trimmed.Length > MaxReasonLength)
            throw Refuse("Reason", $"The reason can't be longer than {MaxReasonLength} characters.");
        return trimmed;
    }

    private static ModelValidationException Refuse(string key, string message) => new([(key, message)]);

    #endregion
}
