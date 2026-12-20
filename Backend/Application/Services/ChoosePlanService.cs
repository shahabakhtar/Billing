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
using Microsoft.Extensions.Options;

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

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;
    private readonly IEmailService _emails;
    private readonly AdminPortalConfig _portal;

    public ChoosePlanService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IPlanRepository plans,
        IApplicationRepository applications, IRegionRepository regions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, ICurrentUser currentUser, TimeProvider clock, IEmailService emails,
        IOptions<AdminPortalConfig> portal)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _invoices = invoices;
        _company = company;
        _currentUser = currentUser;
        _clock = clock;
        _emails = emails;
        _portal = portal.Value;
    }

    public Task<FitCheckResultDto> CheckFit(Guid organizationId, FitCheckRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new FitCheckResultDto());

    public async Task<UnusedAmountPreviewDto> PreviewUnusedAmount(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var current = await LoadCurrentSubscriptionAsync(organizationId);
        if (current is not { Status: SubscriptionStatus.Active })
            return new UnusedAmountPreviewDto();

        var today = BillingPeriod.Today(_clock);
        var components = await LoadCreditComponentsAsync(organizationId, current);
        var lines = components
            .Select(component => BuildLine(component.Description, component.Invoice, component.NetAmount, component.Start, component.End, today))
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
        var organization = await _organizations.GetBySpec(
            new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);
        var current = await LoadCurrentSubscriptionAsync(organizationId);
        if (current is { Status: SubscriptionStatus.Pending })
            throw new UserVisibleException(PendingMessage, showToast: true);

        var countryCode = organization.Detail!.CountryCode;
        var region = await _regions.GetRegionForCountryAsync(countryCode, cancellationToken)
            ?? throw new UserVisibleException("There is no default region yet. Add a region before choosing a plan.", showToast: true);
        var plan = await _plans.GetBySpec(new PlanSpecification
        {
            Id = request.PlanId,
            AnyPriceRegionId = region.Id,
            IncludeApplications = true,
            IncludeActivePricesInRegionId = region.Id
        }) ?? throw new UserVisibleException(
            "This plan can't be given to this organization: it isn't on sale or has no active price in its region.",
            key: nameof(request.PlanId));
        var version = plan.Versions.Single(item => item.IsCurrent);
        var polarPrice = BillingPricing.PolarPrice(version, region.Id);
        var price = (polarPrice ?? BillingPricing.CashPrice(version, region.Id))!;
        var applicationIds = version.Applications.Select(item => item.ApplicationId).ToList();
        var applications = await _applications.GetListBySpec(new ApplicationSpecification { Ids = applicationIds, IncludeFeatures = true });

        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);

        (decimal Amount, string Description)? credit = null;
        if (current is { Status: SubscriptionStatus.Active })
        {
            var components = await LoadCreditComponentsAsync(organizationId, current);
            var amount = Math.Round(components.Sum(component => PlanChangeCredit.ForLine(component.NetAmount, component.Start, component.End, today)), 2);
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

    private sealed record CreditComponent(string Description, BillingInvoice Invoice, decimal NetAmount, DateOnly Start, DateOnly End);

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
            components.Add(new CreditComponent(description, invoice, extra.ChargedAmount * DiscountScale(invoice), start, end));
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

    private static UnusedAmountLineDto BuildLine(string description, BillingInvoice invoice, decimal amount, DateOnly start, DateOnly end, DateOnly today)
        => new()
        {
            Description = description,
            InvoiceNumber = invoice.Number,
            InvoiceKind = invoice.Kind,
            PeriodStart = start,
            PeriodLastDay = BillingPeriod.LastDay(end),
            Amount = amount,
            RemainingDays = BillingPeriod.DaysLeft(start, end, today),
            PeriodDays = BillingPeriod.DaysInPeriod(start, end),
            Credit = PlanChangeCredit.ForLine(amount, start, end, today)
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
