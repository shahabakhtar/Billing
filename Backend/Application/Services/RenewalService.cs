using Billing.Application.Abstractions;
using Billing.Application.Emails;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.Services;

/// <summary>
/// Renews paid subscriptions whose cycle has ended: the next subscription with a fresh copy of the plan and its
/// renewal invoice, or a cancellation when the plan can no longer be renewed (see "Renewal and non-payment").
/// </summary>
public class RenewalService
{
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IOrganizationRepository _organizations;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly IEmailService _emails;
    private readonly TimeProvider _clock;
    private readonly ILogger<RenewalService> _logger;

    public RenewalService(
        ISubscriptionRepository subscriptions, IOrganizationRepository organizations, IPlanRepository plans,
        IApplicationRepository applications, IRegionRepository regions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, IEmailService emails, TimeProvider clock, ILogger<RenewalService> logger)
    {
        _subscriptions = subscriptions;
        _organizations = organizations;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _invoices = invoices;
        _company = company;
        _emails = emails;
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
        var previous = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            Id = subscriptionId,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true,
            AsNoTracking = false
        });
        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true });
        if (previous == null || organization?.Detail == null)
            return false;

        var now = _clock.GetUtcNow().UtcDateTime;
        if (previous.RenewalStoppedAt != null || !organization.IsActive)
            return await Cancel(previous, SubscriptionCancellationReason.StoppedByAdmin, now, cancellationToken);

        var region = await _regions.GetRegionForCountryAsync(organization.Detail.CountryCode, cancellationToken);
        var plan = region == null ? null : await _plans.GetBySpec(new PlanSpecification
        {
            Id = planId,
            CashPriceRegionId = region.Id,
            IncludeApplications = true,
            IncludePrices = true
        });
        var version = plan?.Versions.SingleOrDefault(item => item.IsCurrent);
        var price = version == null ? null : BillingPricing.CashPrice(version, region!.Id);
        if (plan == null || version == null || price == null)
            return await Cancel(previous, SubscriptionCancellationReason.PlanUnavailable, now, cancellationToken);

        var applications = await _applications.GetListBySpec(new ApplicationSpecification
        {
            Ids = version.Applications.Select(item => item.ApplicationId).ToList(),
            IncludeFeatures = true
        });
        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);

        // Usage is not counted yet (it comes with the entitlement service), so a plan never fails to fit for now.
        var built = RenewalSubscription.Build(
            previous, organization.Detail.CountryCode, plan, version, price, applications, new Dictionary<Guid, int>(), parties, now);
        if (!built.Fits)
            return await Cancel(previous, SubscriptionCancellationReason.PlanDoesNotFit, now, cancellationToken);

        using var transaction = _invoices.BeginTransaction();
        // Two saves: the old subscription stops being current before the new one is stored, because only one may be.
        previous.Status = SubscriptionStatus.Renewed;
        previous.IsCurrent = false;
        previous.EndedAt = now;
        previous.UpdatedAt = now;
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            return false;

        built.Invoice.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        _subscriptions.TrackNew(built.Subscription, built.Invoice);
        if (owner != null)
            await _emails.QueueAsync(owner.Email, $"{owner.FirstName} {owner.LastName}".Trim(),
                RenewalInvoiceEmail.From(owner.FirstName, organization.Name, plan, previous, built, CompanyDetails(company)), built.Invoice.Id);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            return false;
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<bool> Cancel(TenantSubscription subscription, SubscriptionCancellationReason reason, DateTime now, CancellationToken cancellationToken)
    {
        subscription.Cancel(reason, now);
        return await _subscriptions.TrySaveChangesAsync(cancellationToken);
    }

    private static WelcomeEmailCompany CompanyDetails(CompanyProfile? company)
    {
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        return new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address);
    }
}
