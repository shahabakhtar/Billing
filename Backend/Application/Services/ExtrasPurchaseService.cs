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

namespace Billing.Application.Services;

/// <summary>
/// Extra units bought in the middle of a billing period (T44 in the roadmap). Only an Active subscription can buy,
/// one Extras invoice may be open at a time, and the extras are usable from the day that invoice is paid.
/// </summary>
public sealed class ExtrasPurchaseService
{
    public const string NotActiveMessage = "Only an active subscription can buy extras for now.";
    public const string OpenInvoiceMessage = "An extras invoice is already waiting to be paid. Only one can be open at a time.";
    public const string ChangedMessage = "This subscription changed while you were buying extras. Reload and try again.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly TimeProvider _clock;
    private readonly IEmailService _emails;
    private readonly AdminPortalConfig _portal;
    private readonly ISuitesClient _suites;
    private readonly IPolarClient _polar;
    private readonly PolarPaymentService _polarPayments;
    private readonly ILogger<ExtrasPurchaseService> _logger;

    public ExtrasPurchaseService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, TimeProvider clock, IEmailService emails, IOptions<AdminPortalConfig> portal,
        ISuitesClient suites, IPolarClient polar, PolarPaymentService polarPayments, ILogger<ExtrasPurchaseService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _invoices = invoices;
        _company = company;
        _clock = clock;
        _emails = emails;
        _portal = portal.Value;
        _suites = suites;
        _polar = polar;
        _polarPayments = polarPayments;
        _logger = logger;
    }

    public async Task<ExtrasOptionsDto> GetOptions(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var organization = await LoadOrganizationAsync(organizationId);
        var subscription = await LoadCurrentSubscriptionAsync(organizationId, tracking: false);
        if (subscription is not { Status: SubscriptionStatus.Active })
            return new ExtrasOptionsDto { BlockedMessage = NotActiveMessage };

        var today = BillingPeriod.Today(_clock);
        var periodDays = BillingPeriod.DaysInPeriod(subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd);
        var daysLeft = BillingPeriod.DaysLeft(subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd, today);
        var openInvoice = OpenExtrasInvoice(subscription);
        var usage = await GetSuitesUsageAsync(organization, cancellationToken);
        var currency = subscription.PlanPrice!.Currency;

        return new ExtrasOptionsDto
        {
            BlockedMessage = openInvoice != null ? OpenInvoiceMessage : daysLeft == 0 ? ExtrasPurchase.NoDaysLeftMessage : null,
            OpenInvoiceId = openInvoice?.Id,
            OpenInvoiceNumber = openInvoice?.Number,
            Currency = currency,
            PeriodStart = subscription.CurrentPeriodStart,
            PeriodLastDay = BillingPeriod.LastDay(subscription.CurrentPeriodEnd),
            DaysLeft = daysLeft,
            PeriodDays = periodDays,
            UsageAvailable = usage.Available,
            Features = subscription.PlanApplications
                .OrderBy(application => application.Application.Name)
                .SelectMany(application => application.Features
                    .Where(feature => feature.IsEnabled)
                    .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                    .Select(feature => (Feature: feature, Extra: subscription.PlanPrice.FeatureExtras.FirstOrDefault(extra => extra.SubscriptionPlanFeatureId == feature.Id)))
                    .Where(item => item.Extra != null)
                    .Select(item => ToOption(subscription, item.Feature, item.Extra!.ExtraPackAmount, daysLeft, periodDays, currency,
                        application.ApplicationId == Applications.SuitesId ? usage.Values : null)))
                .ToList()
        };
    }

    public async Task<BuyExtrasResultDto> Buy(Guid organizationId, BuyExtrasRequest request, CancellationToken cancellationToken = default)
    {
        var organization = await LoadOrganizationAsync(organizationId);
        var subscription = await LoadCurrentSubscriptionAsync(organizationId, tracking: true);
        if (subscription is not { Status: SubscriptionStatus.Active })
            throw new UserVisibleException(NotActiveMessage, showToast: true);
        if (OpenExtrasInvoice(subscription) != null)
            throw new UserVisibleException(OpenInvoiceMessage, showToast: true);

        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail!.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);
        var now = _clock.GetUtcNow().UtcDateTime;
        var built = ExtrasPurchase.Build(subscription, request.Extras, parties, now);
        var chargeCard = await HasSavedCardAsync(organization, subscription, cancellationToken);

        // Saving the subscription too makes its row version refuse a second purchase made at the same moment.
        subscription.UpdatedAt = now;
        using var transaction = _invoices.BeginTransaction();
        built.Invoice.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        _subscriptions.TrackNew([built.Invoice, .. built.Extras]);
        if (owner != null && !chargeCard)
            await QueueInvoiceEmail(owner, organization.Name, subscription, built, company);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            throw new UserVisibleException(ChangedMessage, showToast: true);
        await transaction.CommitAsync(cancellationToken);

        // Like a renewal: the saved card is charged once the invoice exists, and the order.paid webhook tells the owner it was paid.
        if (chargeCard
            && !await _polarPayments.TryChargeSavedCardAsync(built.Invoice, organization, owner?.Email ?? string.Empty, owner?.FullName ?? string.Empty, owner?.FirstName ?? string.Empty, cancellationToken)
            && owner != null)
        {
            await QueueInvoiceEmail(owner, organization.Name, subscription, built, company);
            await _invoices.SaveChangesAsync(cancellationToken);
        }

        return new BuyExtrasResultDto
        {
            InvoiceId = built.Invoice.Id,
            InvoiceNumber = built.Invoice.Number,
            Currency = built.Invoice.Currency,
            Total = built.Invoice.Total,
            DueOn = built.Invoice.DueOn
        };
    }

    #region Private helpers

    private sealed record SuitesUsage(bool Available, IReadOnlyDictionary<string, int>? Values);

    private async Task<Organization> LoadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private Task<TenantSubscription?> LoadCurrentSubscriptionAsync(Guid organizationId, bool tracking) => _subscriptions.GetBySpec(new SubscriptionSpecification
    {
        TenantIds = [organizationId],
        IsCurrent = true,
        IgnoreQueryFilters = true,
        IncludePlanCopy = true,
        IncludeUnpaidInvoices = true,
        AsNoTracking = !tracking
    });

    private static BillingInvoice? OpenExtrasInvoice(TenantSubscription subscription)
        => subscription.Invoices.FirstOrDefault(invoice => invoice.Kind == InvoiceKind.Extras && invoice.Status is InvoiceStatus.Open or InvoiceStatus.Overdue);

    private static ExtrasOptionFeatureDto ToOption(
        TenantSubscription subscription, SubscriptionPlanFeature feature, decimal packAmount, int daysLeft, int periodDays,
        Currency currency, IReadOnlyDictionary<string, int>? usage)
    {
        var held = subscription.FeatureAdjustments
            .Where(extra => extra.ApplicationFeatureId == feature.ApplicationFeatureId
                && extra.Status is FeatureAdjustmentStatus.Active or FeatureAdjustmentStatus.PendingPayment)
            .Sum(extra => extra.Quantity);
        return new ExtrasOptionFeatureDto
        {
            ApplicationFeatureId = feature.ApplicationFeatureId,
            ApplicationName = feature.PlanApplication.Application.Name,
            Label = SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature),
            Included = feature.Quantity ?? 0,
            Held = held,
            MoreAllowed = Math.Max(0, feature.MaxAdditionalQuantity - held),
            Step = feature.AdditionalQuantityStep,
            FullPackAmount = packAmount,
            PackAmount = periodDays > 0 ? BillingPricing.Prorate(packAmount, daysLeft, periodDays, currency) : 0,
            Usage = usage != null && usage.TryGetValue(feature.ApplicationFeature.Code, out var used) ? used : null
        };
    }

    // Only Company Suits reports usage for now. The dialog still opens without it: usage is shown, never required.
    private async Task<SuitesUsage> GetSuitesUsageAsync(Organization organization, CancellationToken cancellationToken)
    {
        var link = organization.Applications.FirstOrDefault(item => item.ApplicationId == Applications.SuitesId);
        if (link == null)
            return new SuitesUsage(true, null);
        try
        {
            return new SuitesUsage(true, await _suites.GetUsageAsync(link.ExternalOrganizationId, cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Reading the usage of Company Suits organization {SuitesOrganizationId} failed.", link.ExternalOrganizationId);
            return new SuitesUsage(false, null);
        }
    }

    private async Task<bool> HasSavedCardAsync(Organization organization, TenantSubscription subscription, CancellationToken cancellationToken)
    {
        if (subscription.PlanPrice!.Gateway.Code != BillingGateways.Polar || string.IsNullOrEmpty(organization.PolarCustomerId))
            return false;
        try
        {
            return await _polar.HasSavedPaymentMethodAsync(organization.PolarCustomerId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Without an answer the owner gets the pay link, so a Polar failure never blocks the purchase.
            _logger.LogWarning(exception, "Could not check Polar for a saved card for organization {OrganizationId}.", organization.Id);
            return false;
        }
    }

    private Task QueueInvoiceEmail(User owner, string organizationName, TenantSubscription subscription, ExtrasPurchase.Result built, CompanyProfile? company)
    {
        var invoice = built.Invoice;
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        var isPaidOnline = subscription.PlanPrice!.Gateway.Code == BillingGateways.Polar;
        var extras = string.Join(" and ", built.Extras.Select(extra => $"{extra.Quantity} extra {ExtraName(subscription, extra.ApplicationFeatureId)}"));
        var email = new ExtrasInvoiceEmail(
            owner.FirstName ?? string.Empty,
            organizationName,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            extras,
            BillingPeriod.PayableUntil(invoice.DueOn),
            BillingPeriod.LastDay(invoice.PeriodEnd),
            isPaidOnline ? _portal.PayLink(invoice.Id) : null,
            new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address));
        return _emails.QueueAsync(owner.Email, owner.FullName, email, invoice.Id);
    }

    private static string ExtraName(TenantSubscription subscription, Guid applicationFeatureId)
    {
        var feature = subscription.PlanApplications.SelectMany(application => application.Features)
            .First(item => item.ApplicationFeatureId == applicationFeatureId);
        return $"{feature.PlanApplication.Application.Name} {SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature)}";
    }

    #endregion
}
