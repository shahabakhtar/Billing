using Billing.Application.Abstractions;
using Billing.Application.Emails;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Services;

/// <summary>
/// Renews paid subscriptions whose cycle has ended, in place: the copy of the plan is refreshed and the renewal invoice is
/// issued, or the subscription is cancelled when the plan can no longer be renewed (see "Renewal and non-payment").
/// </summary>
public class RenewalService
{
    public const string ExtrasPeriodEndedReason = "The billing period ended before it was paid.";

    private readonly ISubscriptionRepository _subscriptions;
    private readonly IOrganizationRepository _organizations;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly IEmailService _emails;
    private readonly IPolarClient _polar;
    private readonly ISuitesClient _suites;
    private readonly PolarPaymentService _polarPayments;
    private readonly TimeProvider _clock;
    private readonly ILogger<RenewalService> _logger;

    public RenewalService(
        ISubscriptionRepository subscriptions, IOrganizationRepository organizations, IPlanRepository plans,
        IApplicationRepository applications, IRegionRepository regions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, IEmailService emails, IPolarClient polar, ISuitesClient suites,
        PolarPaymentService polarPayments, TimeProvider clock, ILogger<RenewalService> logger)
    {
        _subscriptions = subscriptions;
        _organizations = organizations;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _invoices = invoices;
        _company = company;
        _emails = emails;
        _polar = polar;
        _suites = suites;
        _polarPayments = polarPayments;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Safe to run as often as wanted: a renewed subscription is no longer due. Returns how many were handled.</summary>
    public async Task<int> RenewDueSubscriptions(CancellationToken cancellationToken = default)
    {
        var today = BillingPeriod.Today(_clock);
        var due = await _subscriptions.GetListBySpec(
            new SubscriptionSpecification { IsCurrent = true, RenewOn = today, IgnoreQueryFilters = true },
            subscription => new { subscription.Id, subscription.TenantId, PlanId = subscription.BillingPlanVersion.BillingPlanId });

        var handled = 0;
        foreach (var item in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await RenewOne(item.Id, item.TenantId, item.PlanId, cancellationToken))
                    handled++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One organization's problem must not stop the others; the next run tries it again.
                _subscriptions.DiscardChanges();
                _logger.LogError(exception, "Renewing subscription {SubscriptionId} failed.", item.Id);
            }
        }
        return handled;
    }

    private async Task<bool> RenewOne(Guid subscriptionId, Guid organizationId, Guid planId, CancellationToken cancellationToken)
    {
        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            Id = subscriptionId,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true,
            IncludeUnpaidInvoices = true,
            AsNoTracking = false
        });
        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true });
        if (subscription == null || organization?.Detail == null)
            return false;

        var now = _clock.GetUtcNow().UtcDateTime;
        // Extras bought for the period that just ended can no longer be paid, whatever happens to the subscription next.
        subscription.CancelOpenExtrasInvoices(ExtrasPeriodEndedReason, now);
        if (!organization.IsActive)
            return await Cancel(subscription, SubscriptionCancellationReason.StoppedByAdmin, now, cancellationToken);

        var switchedOff = await _plans.GetBySpec(new PlanSpecification { Id = planId, IsActive = false });
        if (switchedOff != null)
            return await Cancel(subscription, SubscriptionCancellationReason.StoppedByAdmin, now, cancellationToken, organization, switchedOff.Name);

        var region = await _regions.GetRegionForCountryAsync(organization.Detail.CountryCode, cancellationToken);
        var plan = region == null ? null : await _plans.GetBySpec(new PlanSpecification
        {
            Id = planId,
            AnyPriceRegionId = region.Id,
            IncludeApplications = true,
            IncludePrices = true
        });

        var version = plan?.Versions.SingleOrDefault(item => item.IsCurrent);
        var cashPrice = version == null ? null : BillingPricing.CashPrice(version, region!.Id);
        var polarPrice = version == null ? null : BillingPricing.PolarPrice(version, region!.Id);
        var savedCard = polarPrice != null
            && !string.IsNullOrEmpty(organization.PolarCustomerId)
            && await _polar.HasSavedPaymentMethodAsync(organization.PolarCustomerId, cancellationToken);
        var price = savedCard ? polarPrice : cashPrice;
        if (plan == null || version == null || price == null)
            return await Cancel(subscription, SubscriptionCancellationReason.PlanUnavailable, now, cancellationToken);

        var applications = await _applications.GetListBySpec(new ApplicationSpecification
        {
            Ids = version.Applications.Select(item => item.ApplicationId).ToList(),
            IncludeFeatures = true
        });
        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);

        var usageExtras = await GetUsageExtras(organization, version, applications, cancellationToken);
        var built = usageExtras == null ? null : RenewalSubscription.Renew(
            subscription, organization.Detail.CountryCode, plan, version, price, applications, usageExtras, parties, now);
        if (built == null)
            return await Cancel(subscription, SubscriptionCancellationReason.PlanDoesNotFit, now, cancellationToken);

        using var transaction = _invoices.BeginTransaction();
        built.Invoice.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        _subscriptions.TrackNew(built.Added);
        _subscriptions.Remove(built.Removed);
        var ownerName = owner == null ? "" : $"{owner.FirstName} {owner.LastName}".Trim();
        if (owner != null && (!savedCard || built.Invoice.Total == 0))
            await _emails.QueueAsync(owner.Email, ownerName,
                RenewalInvoiceEmail.From(owner.FirstName, organization.Name, plan, built, CompanyDetails(company)), built.Invoice.Id);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            return false;
        await transaction.CommitAsync(cancellationToken);

        if (savedCard && built.Invoice.Total > 0)
            await _polarPayments.ChargeRenewalAsync(
                built.Invoice, organization, owner?.Email ?? "", ownerName, owner?.FirstName ?? "", cancellationToken);
        return true;
    }

    // Null when the usage does not fit the plan. When Suites does not answer this throws, so the renewal waits for the next run.
    // Only Suites reports usage for now.
    private async Task<Dictionary<Guid, int>?> GetUsageExtras(
        Organization organization, BillingPlanVersion version, IReadOnlyCollection<ProductApplication> applications, CancellationToken cancellationToken)
    {
        var suites = applications.FirstOrDefault(application => application.Id == Applications.SuitesId);
        var link = organization.Applications.FirstOrDefault(item => item.ApplicationId == Applications.SuitesId);
        if (suites == null || link == null)
            return [];

        var usage = await _suites.GetUsageAsync(link.ExternalOrganizationId, cancellationToken);
        return UsageExtras.Needed(version, suites, usage);
    }

    private async Task<bool> Cancel(
        TenantSubscription subscription, SubscriptionCancellationReason reason, DateTime now, CancellationToken cancellationToken,
        Organization? organization = null, string? planName = null)
    {
        subscription.Cancel(reason, now);
        var owner = organization?.Detail?.OwnerUser;
        if (planName != null && owner != null)
        {
            var company = await _company.GetProfileAsync(cancellationToken);
            await _emails.QueueAsync(owner.Email, $"{owner.FirstName} {owner.LastName}".Trim(),
                new SubscriptionEndedEmail(owner.FirstName, organization!.Name, planName, CompanyDetails(company)));
        }
        return await _subscriptions.TrySaveChangesAsync(cancellationToken);
    }

    private static WelcomeEmailCompany CompanyDetails(CompanyProfile? company)
    {
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        return new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address);
    }
}
