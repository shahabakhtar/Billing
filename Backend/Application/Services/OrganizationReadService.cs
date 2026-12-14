using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>The organizations list, the organization page and its invoices, for admins.</summary>
public sealed class OrganizationReadService
{
    public const int MaxPageSize = 100;

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IInvoiceRepository _invoices;
    private readonly IUserRepository _users;

    public OrganizationReadService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IInvoiceRepository invoices, IUserRepository users)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _invoices = invoices;
        _users = users;
    }

    public async Task<PaginatedResponse<OrganizationListItemDto>> GetList(PaginationRequest? request)
    {
        var specification = new OrganizationSpecification
        {
            IgnoreQueryFilters = true,
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SortBy = request?.SortBy ?? "",
            SortDescending = string.Equals(request?.SortMode, "desc", StringComparison.OrdinalIgnoreCase)
        };
        // Status, plan and region belong to the current subscription: find those organizations first.
        var subscriptionFilter = new SubscriptionSpecification { IsCurrent = true, IgnoreQueryFilters = true };
        subscriptionFilter.BindFilters(request?.Filters);
        if (subscriptionFilter.FiltersOrganizations)
            specification.Ids = await _subscriptions.GetListBySpec(subscriptionFilter, subscription => subscription.TenantId);

        var page = await _organizations.GetPaginatedListBySpec(specification, Page(request), organization => new OrganizationListItemDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Slug = organization.Slug,
            IsActive = organization.IsActive,
            CreatedAt = organization.CreatedAt,
            CountryCode = organization.Detail != null ? organization.Detail.CountryCode : "",
            CountryName = organization.Detail != null ? organization.Detail.Country.Name : "",
            OwnerName = organization.Detail != null && organization.Detail.OwnerUser != null
                ? organization.Detail.OwnerUser.FirstName + " " + organization.Detail.OwnerUser.LastName
                : null,
            OwnerEmail = organization.Detail != null && organization.Detail.OwnerUser != null ? organization.Detail.OwnerUser.Email : null
        });

        var summaries = await CurrentSubscriptions(page.Items.Select(item => item.Id).ToList());
        foreach (var item in page.Items)
            item.Subscription = summaries.GetValueOrDefault(item.Id);
        return page;
    }

    public async Task<OrganizationDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
    {
        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = id, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", id);
        var detail = organization.Detail;
        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [id],
            IsCurrent = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });
        var unpaid = await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IsUnpaid = true, IgnoreQueryFilters = true, OldestDueFirst = true },
            invoice => new { invoice.Id, invoice.Number, invoice.Currency, invoice.Total, invoice.DueOn });
        var invoiceCount = (await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IgnoreQueryFilters = true }, invoice => invoice.Id)).Count;
        var unpaidNumbers = unpaid.ToDictionary(invoice => invoice.Id, invoice => invoice.Number);

        var owner = detail?.OwnerUser;
        var planApplicationIds = subscription?.PlanApplications.Select(application => application.ApplicationId).ToHashSet() ?? [];
        var applications = subscription?.PlanApplications
            .OrderBy(application => application.SortOrder)
            .Select(application => new OrganizationApplicationDto
            {
                ApplicationId = application.ApplicationId,
                Name = application.Application.Name,
                InPlan = application.Features.Any(feature => feature.IsEnabled),
                ExternalOrganizationId = NullIfEmpty(organization.Applications
                    .FirstOrDefault(link => link.ApplicationId == application.ApplicationId && link.IsActive)?.ExternalOrganizationId)
            })
            .ToList() ?? [];

        return new OrganizationDetailsDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Slug = organization.Slug,
            IsActive = organization.IsActive,
            CreatedAt = organization.CreatedAt,
            TrialUsedAt = organization.TrialUsedAt,
            LegalName = detail?.LegalName ?? "",
            RegistrationNumber = detail?.RegistrationNumber ?? "",
            Email = detail?.Email ?? "",
            PhoneNumber = detail?.PhoneNumber ?? "",
            Website = detail?.Website ?? "",
            CountryCode = detail?.CountryCode ?? "",
            CountryName = detail?.Country?.Name ?? "",
            Address = detail?.Address == null ? null : AddressText(detail.Address, detail.Country?.Name),
            CompanySize = detail?.CompanySize,
            Industry = detail?.Industry,
            ReferralSource = detail?.ReferralSource,
            Currency = organization.Settings?.DefaultCurrency,
            TimeZone = organization.Settings?.TimeZone ?? "",
            DateFormat = organization.Settings?.DateFormat ?? "",
            Users = owner == null
                ? []
                : [new OrganizationUserDto
                {
                    Id = owner.Id,
                    FirstName = owner.FirstName,
                    LastName = owner.LastName,
                    Email = owner.Email,
                    IsOwner = true,
                    AddedAt = organization.CreatedAt
                }],
            Subscription = subscription == null ? null : ToSubscription(subscription, unpaidNumbers),
            NextInvoice = unpaid.Select(invoice => new OrganizationNextInvoiceDto
            {
                Id = invoice.Id,
                Number = invoice.Number,
                Currency = invoice.Currency,
                Total = invoice.Total,
                DueOn = invoice.DueOn
            }).FirstOrDefault(),
            InvoiceCount = invoiceCount,
            Applications = applications
        };
    }

    public async Task<List<OrganizationInvoiceDto>> GetInvoices(Guid id, CancellationToken cancellationToken = default)
    {
        await ThrowIfMissing(id);
        var invoices = await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IgnoreQueryFilters = true, NewestFirst = true },
            invoice => new
            {
                invoice.Id,
                invoice.Number,
                invoice.Kind,
                invoice.Status,
                invoice.Currency,
                invoice.Total,
                invoice.PlanNameSnapshot,
                invoice.IntervalSnapshot,
                invoice.PeriodStart,
                invoice.PeriodEnd,
                invoice.IssuedAt,
                invoice.DueOn
            });
        return invoices.Select(invoice => new OrganizationInvoiceDto
        {
            Id = invoice.Id,
            Number = invoice.Number,
            Kind = invoice.Kind,
            Status = invoice.Status,
            Currency = invoice.Currency,
            Total = invoice.Total,
            PlanName = invoice.PlanNameSnapshot,
            PeriodStart = invoice.PeriodStart,
            PeriodLastDay = BillingPeriod.LastDay(invoice.PeriodEnd),
            IssuedAt = invoice.IssuedAt,
            DueOn = invoice.DueOn,
            PayableUntil = PayableUntil(invoice.DueOn, invoice.IntervalSnapshot)
        }).ToList();
    }

    public async Task<OrganizationInvoiceDetailsDto> GetInvoice(Guid id, Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId, TenantId = id, IgnoreQueryFilters = true, IncludeLines = true })
            ?? throw new NotFoundException("Invoice", invoiceId);
        var subscription = await _subscriptions.GetBySpec(
            new SubscriptionSpecification { Id = invoice.TenantSubscriptionId, IgnoreQueryFilters = true },
            item => new
            {
                item.TrialEndsAt,
                GatewayName = item.PlanPrice != null ? item.PlanPrice.Gateway.Name : item.BillingPlanPrice.Gateway.Name
            });
        var paid = invoice.Status == InvoiceStatus.Paid;
        var owed = invoice.Status is InvoiceStatus.Open or InvoiceStatus.Overdue or InvoiceStatus.PartiallyPaid;
        return new OrganizationInvoiceDetailsDto
        {
            Id = invoice.Id,
            Number = invoice.Number,
            Kind = invoice.Kind,
            Status = invoice.Status,
            Currency = invoice.Currency,
            Total = invoice.Total,
            // Payments are recorded in full only (T41), so an unpaid invoice owes its whole total.
            AmountDue = owed ? invoice.Total : 0,
            PlanName = invoice.PlanNameSnapshot,
            Interval = invoice.IntervalSnapshot,
            GatewayName = subscription?.GatewayName ?? "",
            PeriodStart = invoice.PeriodStart,
            PeriodLastDay = BillingPeriod.LastDay(invoice.PeriodEnd),
            IssuedAt = invoice.IssuedAt,
            DueOn = invoice.DueOn,
            PayableUntil = PayableUntil(invoice.DueOn, invoice.IntervalSnapshot),
            PaidAt = paid ? invoice.PaidAt : null,
            TrialEndsAt = invoice.Kind == InvoiceKind.First ? subscription?.TrialEndsAt : null,
            SellerName = invoice.SellerName,
            SellerAddress = invoice.SellerAddress,
            SellerEmail = invoice.SellerEmail,
            PayerName = invoice.PayerName,
            PayerAddress = invoice.PayerAddress,
            PayerEmail = invoice.PayerEmail,
            Lines = invoice.Lines.OrderBy(line => line.SortOrder).Select(line => new OrganizationInvoiceLineDto
            {
                LineType = line.LineType,
                Description = line.Description,
                Quantity = line.Quantity,
                UnitAmount = line.UnitAmount,
                LineTotal = line.LineTotal,
                PeriodStart = line.PeriodStart,
                PeriodLastDay = line.PeriodEnd == null ? null : BillingPeriod.LastDay(line.PeriodEnd.Value)
            }).ToList()
        };
    }

    public async Task<OwnerEmailCheckDto> CheckOwnerEmail(string? email, CancellationToken cancellationToken = default)
    {
        var value = email?.Trim() ?? "";
        if (value.Length == 0)
            return new OwnerEmailCheckDto();
        var user = await _users.GetBySpec(new UserSpecification { IgnoreQueryFilters = true, Email = value, MatchEmailExactly = true });
        if (user == null)
            return new OwnerEmailCheckDto();
        if (user.Portal == Portal.System)
            return new OwnerEmailCheckDto { Status = OwnerEmailStatus.Admin };

        var owned = await _organizations.GetListBySpec(
            new OrganizationSpecification { IgnoreQueryFilters = true, OwnerUserId = user.Id }, organization => organization.Id);
        return new OwnerEmailCheckDto
        {
            Status = OwnerEmailStatus.OrganizationUser,
            FirstName = user.FirstName,
            LastName = user.LastName,
            OwnedOrganizations = owned.Count
        };
    }

    private async Task<Dictionary<Guid, OrganizationSubscriptionSummaryDto>> CurrentSubscriptions(List<Guid> organizationIds)
    {
        if (organizationIds.Count == 0)
            return [];
        var rows = await _subscriptions.GetListBySpec(
            new SubscriptionSpecification { TenantIds = organizationIds, IsCurrent = true, IgnoreQueryFilters = true },
            subscription => new
            {
                subscription.TenantId,
                Summary = new OrganizationSubscriptionSummaryDto
                {
                    Id = subscription.Id,
                    Status = subscription.Status,
                    PlanId = subscription.BillingPlanVersion.BillingPlanId,
                    PlanName = subscription.BillingPlanVersion.Plan.Name,
                    IsUnrestricted = subscription.BillingPlanVersion.Plan.IsUnrestricted,
                    RegionName = subscription.PlanPrice != null ? subscription.PlanPrice.Region.Name : subscription.BillingPlanPrice.Region.Name,
                    TrialEndsAt = subscription.TrialEndsAt,
                    CurrentPeriodStart = subscription.CurrentPeriodStart,
                    CurrentPeriodLastDay = subscription.CurrentPeriodEnd
                },
                NextDue = subscription.Invoices
                    .Where(invoice => invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.PartiallyPaid)
                    .OrderBy(invoice => invoice.DueOn)
                    .Select(invoice => (DateOnly?)invoice.DueOn)
                    .FirstOrDefault()
            });
        foreach (var row in rows)
        {
            // CurrentPeriodLastDay holds the period's end here, which is also the renewal date.
            var renewsOn = row.Summary.CurrentPeriodLastDay;
            row.Summary.NextDate = row.NextDue ?? renewsOn;
            row.Summary.CurrentPeriodLastDay = BillingPeriod.LastDay(renewsOn);
        }
        return rows.ToDictionary(row => row.TenantId, row => row.Summary);
    }

    private static OrganizationSubscriptionDto ToSubscription(TenantSubscription subscription, IReadOnlyDictionary<Guid, string> unpaidNumbers)
    {
        var price = subscription.PlanPrice;
        var adjustments = subscription.FeatureAdjustments.Where(adjustment => adjustment.Status != FeatureAdjustmentStatus.Canceled).ToList();
        return new OrganizationSubscriptionDto
        {
            Id = subscription.Id,
            Status = subscription.Status,
            PlanId = subscription.BillingPlanVersion.BillingPlanId,
            PlanName = subscription.BillingPlanVersion.Plan.Name,
            IsUnrestricted = subscription.BillingPlanVersion.Plan.IsUnrestricted,
            VersionNumber = subscription.BillingPlanVersion.VersionNumber,
            Interval = price?.Interval ?? subscription.BillingPlanVersion.Plan.Interval,
            RegionName = price?.Region.Name ?? "",
            GatewayName = price?.Gateway.Name ?? "",
            Currency = price?.Currency ?? default,
            Amount = price?.Amount ?? 0,
            StartedAt = subscription.StartedAt,
            CurrentPeriodStart = subscription.CurrentPeriodStart,
            CurrentPeriodLastDay = BillingPeriod.LastDay(subscription.CurrentPeriodEnd),
            TrialEndsAt = subscription.TrialEndsAt,
            Applications = subscription.PlanApplications.OrderBy(application => application.SortOrder).Select(application =>
                new OrganizationSubscriptionApplicationDto
                {
                    ApplicationId = application.ApplicationId,
                    Name = application.Application.Name,
                    Features = application.Features
                        .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                        .Select(feature =>
                        {
                            var bought = adjustments.Where(adjustment => adjustment.ApplicationFeatureId == feature.ApplicationFeatureId).ToList();
                            var pending = bought.Where(adjustment => adjustment.Status == FeatureAdjustmentStatus.PendingPayment).ToList();
                            return new OrganizationSubscriptionFeatureDto
                            {
                                ApplicationFeatureId = feature.ApplicationFeatureId,
                                Name = feature.ApplicationFeature.Name,
                                Kind = feature.ApplicationFeature.Kind,
                                UnitLabel = feature.ApplicationFeature.UnitLabel,
                                IsEnabled = feature.IsEnabled,
                                IsUnlimited = feature.IsUnlimited,
                                Quantity = feature.Quantity,
                                PendingExtra = pending.Sum(adjustment => adjustment.Quantity),
                                ActiveExtra = bought.Where(adjustment => adjustment.Status == FeatureAdjustmentStatus.Active).Sum(adjustment => adjustment.Quantity),
                                MaxAdditionalQuantity = feature.MaxAdditionalQuantity,
                                AdditionalQuantityStep = feature.AdditionalQuantityStep,
                                PendingInvoiceNumber = pending
                                    .Select(adjustment => adjustment.BillingInvoiceId is { } invoiceId ? unpaidNumbers.GetValueOrDefault(invoiceId) : null)
                                    .FirstOrDefault(number => number != null)
                            };
                        })
                        .ToList()
                }).ToList()
        };
    }

    private async Task ThrowIfMissing(Guid id)
    {
        if (!await _organizations.AnyBySpec(new OrganizationSpecification { Id = id, IgnoreQueryFilters = true }))
            throw new NotFoundException("Organization", id);
    }

    private static DateOnly PayableUntil(DateOnly dueOn, BillingInterval interval)
        => BillingPeriod.LastDay(BillingPeriod.NextStart(dueOn, interval));

    private static string AddressText(Address address, string? countryName)
    {
        var cityLine = string.Join(" ", new[] { address.City, address.State, address.PostalCode }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.Join(", ", new[] { address.Line1, address.Line2, cityLine, countryName }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };
}
