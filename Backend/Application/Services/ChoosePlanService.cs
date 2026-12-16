using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Gives an organization a subscription outside of signing it up: restarting one that was cancelled, or (while it is
/// still Pending, never paid) choosing a different plan. Both are an ordinary first invoice; restart replaces nothing,
/// and a second Pending subscription runs alongside the first until one of the two is paid (see "Choosing a new plan"
/// and "Two Pending subscriptions" in the roadmap).
/// </summary>
public sealed class ChoosePlanService
{
    public const string NotBuiltYetMessage = "Changing plan for a trialing, active or grace subscription isn't built yet.";
    public const string ChangedMessage = "This organization changed while you were choosing a plan. Reload and try again.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly TimeProvider _clock;

    public ChoosePlanService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IPlanRepository plans,
        IApplicationRepository applications, IRegionRepository regions, IInvoiceRepository invoices,
        ICompanyProfileRepository company, TimeProvider clock)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _invoices = invoices;
        _company = company;
        _clock = clock;
    }

    public Task<FitCheckResultDto> CheckFit(Guid organizationId, FitCheckRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new FitCheckResultDto());

    public async Task<ChoosePlanResultDto> Choose(Guid organizationId, ChoosePlanRequest request, CancellationToken cancellationToken = default)
    {
        var organization = await _organizations.GetBySpec(
            new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);
        var current = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = true,
            IgnoreQueryFilters = true
        });
        if (current != null && current.Status != SubscriptionStatus.Pending)
            throw new UserVisibleException(NotBuiltYetMessage, showToast: true);

        var countryCode = organization.Detail!.CountryCode;
        var region = await _regions.GetRegionForCountryAsync(countryCode, cancellationToken)
            ?? throw new UserVisibleException("There is no default region yet. Add a region before choosing a plan.", showToast: true);
        var plan = await _plans.GetBySpec(new PlanSpecification
        {
            Id = request.PlanId,
            CashPriceRegionId = region.Id,
            IncludeApplications = true,
            IncludePrices = true
        }) ?? throw new UserVisibleException(
            "This plan can't be given to this organization: it isn't on sale or has no Cash price in its region.",
            key: nameof(request.PlanId));
        var version = plan.Versions.Single(item => item.IsCurrent);
        var price = BillingPricing.CashPrice(version, region.Id)!;
        var applicationIds = version.Applications.Select(item => item.ApplicationId).ToList();
        var applications = await _applications.GetListBySpec(new ApplicationSpecification { Ids = applicationIds, IncludeFeatures = true });

        var company = await _company.GetProfileAsync(cancellationToken);
        var owner = organization.Detail.OwnerUser;
        var parties = InvoiceParties.For(company, organization, organization.Detail.Country?.Name, owner?.Email ?? string.Empty);
        var now = _clock.GetUtcNow().UtcDateTime;

        // Already Pending: a second Pending subscription runs alongside the first, as a PlanChange invoice.
        // Otherwise there is no current subscription at all, because a cancelled one is never current: a restart.
        var built = current == null
            ? FirstSubscription.Build(organizationId, countryCode, plan, version, price, applications, request.Extras, parties, now,
                allowTrial: false, isCurrent: true, kind: InvoiceKind.First)
            : FirstSubscription.Build(organizationId, countryCode, plan, version, price, applications, request.Extras, parties, now,
                allowTrial: false, isCurrent: false, kind: InvoiceKind.PlanChange);

        using var transaction = _invoices.BeginTransaction();
        built.Invoice.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        _subscriptions.TrackNew([built.Subscription, built.Invoice]);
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
}
