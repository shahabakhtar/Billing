using Billing.Application.Abstractions;
using Billing.Application.Emails;
using Billing.Application.Invoices;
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
    private readonly IPaymentRepository _payments;
    private readonly IGatewayRepository _gateways;
    private readonly IInvoicePdfRenderer _pdf;
    private readonly IApplicationRepository _applications;

    public OrganizationReadService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IInvoiceRepository invoices, IUserRepository users,
        IPaymentRepository payments, IGatewayRepository gateways, IInvoicePdfRenderer pdf, IApplicationRepository applications)
    {
        _applications = applications;
        _organizations = organizations;
        _subscriptions = subscriptions;
        _invoices = invoices;
        _users = users;
        _payments = payments;
        _gateways = gateways;
        _pdf = pdf;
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
        // With nothing current, the page shows how the latest one ended.
        subscription ??= await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [id],
            NewestFirst = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });
        var unpaid = await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IsUnpaid = true, IgnoreQueryFilters = true, OldestDueFirst = true },
            invoice => new { invoice.Id, invoice.Number, invoice.Kind, invoice.Currency, invoice.Total, invoice.DueOn });
        var invoiceCount = (await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IgnoreQueryFilters = true }, invoice => invoice.Id)).Count;
        var unpaidNumbers = unpaid.ToDictionary(invoice => invoice.Id, invoice => invoice.Number);

        var owner = detail?.OwnerUser;
        var applications = await ListApplicationsAsync(organization, subscription);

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
            Address = detail?.Address == null ? null : detail.Address.ToText(detail.Country?.Name),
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
                Kind = invoice.Kind,
                Currency = invoice.Currency,
                Total = invoice.Total,
                DueOn = invoice.DueOn
            }).FirstOrDefault(),
            InvoiceCount = invoiceCount,
            Applications = applications
        };
    }

    public async Task<PaginatedResponse<OrganizationInvoiceDto>> GetInvoices(Guid id, PaginationRequest? request, CancellationToken cancellationToken = default)
    {
        await ThrowIfMissing(id);
        var specification = new InvoiceSpecification
        {
            TenantId = id,
            IgnoreQueryFilters = true,
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            NewestFirst = string.IsNullOrWhiteSpace(request?.SortBy),
            SortBy = request?.SortBy ?? "",
            SortDescending = !string.Equals(request?.SortMode, "asc", StringComparison.OrdinalIgnoreCase)
        };
        specification.BindFilters(request?.Filters);
        var gateways = await GetGatewaysAsync();
        FilterByGateway(specification, gateways);

        var page = await _invoices.GetPaginatedListBySpec(specification, Page(request), invoice => new OrganizationInvoiceDto
        {
            Id = invoice.Id,
            Number = invoice.Number,
            Kind = invoice.Kind,
            Status = invoice.Status,
            Currency = invoice.Currency,
            Total = invoice.Total,
            PlanName = invoice.PlanNameSnapshot,
            PeriodStart = invoice.PeriodStart,
            PeriodLastDay = invoice.PeriodEnd,
            IssuedAt = invoice.IssuedAt,
            DueOn = invoice.DueOn,
            Interval = invoice.IntervalSnapshot,
            GatewayId = invoice.BillingGatewayId
        });
        foreach (var item in page.Items)
        {
            item.PeriodLastDay = BillingPeriod.LastDay(item.PeriodLastDay);
            item.PayableUntil = BillingPeriod.PayableUntil(item.DueOn);
        }
        ShowGateways(page.Items, gateways);
        return page;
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
                item.StartedAt,
                GatewayName = item.PlanPrice != null ? item.PlanPrice.Gateway.Name : item.BillingPlanPrice.Gateway.Name,
                Applications = item.PlanApplications.OrderBy(application => application.SortOrder).Select(application => application.Application.Name).ToList()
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
            PayableUntil = BillingPeriod.PayableUntil(invoice.DueOn),
            PaidAt = paid ? invoice.PaidAt : null,
            TrialEndsAt = invoice.Kind == InvoiceKind.First ? subscription?.TrialEndsAt : null,
            SellerName = invoice.SellerName,
            SellerAddress = invoice.SellerAddress,
            SellerEmail = invoice.SellerEmail,
            PayerName = invoice.PayerName,
            PayerAddress = invoice.PayerAddress,
            PayerEmail = invoice.PayerEmail,
            StatusLabel = InvoiceWording.StatusLabel(invoice.Status),
            KindLabel = InvoiceWording.KindLabel(invoice.Kind),
            RegionCode = invoice.RegionCodeSnapshot,
            Applications = subscription?.Applications ?? [],
            StartedAt = subscription?.StartedAt,
            PayWith = InvoiceWording.PayWith,
            HowToPay = InvoiceWording.HowToPay(invoice),
            Lines = invoice.Lines.OrderBy(line => line.SortOrder).Select(line => new OrganizationInvoiceLineDto
            {
                LineType = line.LineType,
                Description = line.Description,
                Quantity = line.Quantity,
                UnitAmount = line.UnitAmount,
                LineTotal = line.LineTotal,
                PeriodStart = line.PeriodStart,
                PeriodLastDay = line.PeriodEnd == null ? null : BillingPeriod.LastDay(line.PeriodEnd.Value),
                PeriodText = line.PeriodStart == null || line.PeriodEnd == null ? null : InvoiceWording.LinePeriod(line, invoice)
            }).ToList()
        };
    }

    public async Task<EmailAttachment> GetInvoicePdf(Guid id, Guid invoiceId, CancellationToken cancellationToken = default)
    {
        if (!await _invoices.AnyBySpec(new InvoiceSpecification { Id = invoiceId, TenantId = id, IgnoreQueryFilters = true }))
            throw new NotFoundException("Invoice", invoiceId);
        return await _pdf.RenderAsync(invoiceId, cancellationToken) ?? throw new NotFoundException("Invoice", invoiceId);
    }

    /// <summary>
    /// Every invoice and payment of the organization in date order, with what was owed after each. An invoice that is
    /// cancelled or expired unpaid gets a closing entry, so it stops counting as owed.
    /// </summary>
    public async Task<OrganizationLedgerDto> GetLedger(Guid id, PaginationRequest? request, CancellationToken cancellationToken = default)
    {
        await ThrowIfMissing(id);
        var invoices = await _invoices.GetListBySpec(
            new InvoiceSpecification { TenantId = id, IgnoreQueryFilters = true },
            invoice => new
            {
                invoice.Id,
                invoice.Number,
                invoice.Kind,
                invoice.Status,
                invoice.Currency,
                invoice.Total,
                invoice.IssuedAt,
                invoice.DueOn,
                invoice.IntervalSnapshot,
                invoice.CancelledAt
            });
        var payments = await _payments.GetListBySpec(
            new PaymentSpecification { TenantId = id, Status = PaymentStatus.Succeeded, IgnoreQueryFilters = true },
            payment => new { payment.BillingInvoiceId, payment.BillingGatewayId, payment.Amount, payment.PaidAt, payment.CreatedAt, payment.ExternalPaymentId, payment.RecordedBy });
        var gatewayNames = (await _gateways.GetListBySpec(new GatewaySpecification(), gateway => new { gateway.Id, gateway.Name }))
            .ToDictionary(gateway => gateway.Id, gateway => gateway.Name);
        var recorderIds = payments.Where(payment => payment.RecordedBy != null).Select(payment => payment.RecordedBy!.Value).Distinct().ToList();
        var recorders = recorderIds.Count == 0
            ? []
            : (await _users.GetListBySpec(new UserSpecification { Ids = recorderIds, IgnoreQueryFilters = true }, user => new { user.Id, user.FirstName, user.LastName }))
                .ToDictionary(user => user.Id, user => $"{user.FirstName} {user.LastName}");
        var numbers = invoices.ToDictionary(invoice => invoice.Id, invoice => invoice.Number);
        var paidOn = payments.GroupBy(payment => payment.BillingInvoiceId).ToDictionary(group => group.Key, group => group.Sum(payment => payment.Amount));

        var entries = new List<(DateTime At, int Order, LedgerEntryDto Entry, decimal Effect)>();
        foreach (var invoice in invoices)
        {
            entries.Add((invoice.IssuedAt, 0, new LedgerEntryDto
            {
                Type = LedgerEntryType.Invoice,
                Date = invoice.IssuedAt,
                What = $"Invoice {invoice.Number} issued",
                Detail = $"{InvoiceWording.KindLabel(invoice.Kind)}, due {InvoiceWording.Date(invoice.DueOn)}",
                InvoiceId = invoice.Id,
                InvoiceNumber = invoice.Number,
                Invoiced = invoice.Total
            }, invoice.Total));

            if (invoice.Status is InvoiceStatus.Cancelled or InvoiceStatus.Expired)
            {
                var closedAt = invoice.Status switch
                {
                    InvoiceStatus.Cancelled => invoice.CancelledAt,
                    _ => BillingPeriod.PayableUntil(invoice.DueOn).AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                } ?? invoice.IssuedAt;
                entries.Add((closedAt, 2, new LedgerEntryDto
                {
                    Type = LedgerEntryType.Closed,
                    Date = closedAt,
                    What = $"Invoice {invoice.Number} {invoice.Status.ToString().ToLowerInvariant()}",
                    Detail = "No longer owed",
                    InvoiceId = invoice.Id,
                    InvoiceNumber = invoice.Number
                }, -Math.Max(0, invoice.Total - paidOn.GetValueOrDefault(invoice.Id))));
            }
        }
        foreach (var payment in payments)
        {
            var at = payment.PaidAt ?? payment.CreatedAt;
            var detail = new List<string>();
            if (payment.RecordedBy != null && recorders.TryGetValue(payment.RecordedBy.Value, out var recorder))
                detail.Add($"Recorded by {recorder}");
            if (!string.IsNullOrWhiteSpace(payment.ExternalPaymentId))
                detail.Add($"reference {payment.ExternalPaymentId}");
            detail.Add(numbers.GetValueOrDefault(payment.BillingInvoiceId) ?? "");
            entries.Add((at, 1, new LedgerEntryDto
            {
                Type = LedgerEntryType.Payment,
                Date = at,
                What = $"Payment by {gatewayNames.GetValueOrDefault(payment.BillingGatewayId) ?? "gateway"}",
                Detail = string.Join(" · ", detail.Where(part => part.Length > 0)),
                InvoiceId = payment.BillingInvoiceId,
                InvoiceNumber = numbers.GetValueOrDefault(payment.BillingInvoiceId) ?? "",
                Paid = payment.Amount
            }, -payment.Amount));
        }

        // A payment has a date but no time, so within a day invoices come before payments.
        var ordered = entries.OrderBy(entry => entry.At.Date).ThenBy(entry => entry.Order).ThenBy(entry => entry.At).ToList();
        decimal balance = 0;
        foreach (var entry in ordered)
        {
            balance = Math.Max(0, balance + entry.Effect);
            entry.Entry.BalanceOwed = balance;
        }

        var filters = request?.Filters ?? [];
        var type = FilterValueUtil.TryTakeRaw(filters, "type", "Type", out var rawType) ? FilterValueUtil.ToStringValue(rawType) : null;
        DateOnly? from = FilterValueUtil.TryTakeRaw(filters, "from", "From", out var rawFrom) && FilterValueUtil.TryParseDate(rawFrom, out var parsedFrom) ? parsedFrom : null;
        DateOnly? to = FilterValueUtil.TryTakeRaw(filters, "to", "To", out var rawTo) && FilterValueUtil.TryParseDate(rawTo, out var parsedTo) ? parsedTo : null;
        var term = request?.SearchTerm?.Trim().ToLowerInvariant();
        var shown = ordered.Select(entry => entry.Entry).Where(entry =>
            (string.IsNullOrEmpty(type) || (string.Equals(type, "payment", StringComparison.OrdinalIgnoreCase)
                ? entry.Type == LedgerEntryType.Payment
                : string.Equals(type, "invoice", StringComparison.OrdinalIgnoreCase) ? entry.Type != LedgerEntryType.Payment : true))
            && (from == null || DateOnly.FromDateTime(entry.Date) >= from)
            && (to == null || DateOnly.FromDateTime(entry.Date) <= to)
            && (string.IsNullOrEmpty(term) || (entry.What + " " + entry.Detail).ToLowerInvariant().Contains(term))).ToList();

        var paging = Page(request);
        var items = shown.Skip((paging.PageNumber - 1) * paging.PageSize).Take(paging.PageSize).ToList();
        var open = invoices.Where(invoice => invoice.Status is not (InvoiceStatus.Cancelled or InvoiceStatus.Expired)).ToList();
        return new OrganizationLedgerDto(items, shown.Count, paging.PageNumber, paging.PageSize)
        {
            Currency = invoices.Count == 0 ? null : invoices[0].Currency,
            TotalInvoiced = open.Sum(invoice => invoice.Total),
            TotalPaid = payments.Sum(payment => payment.Amount),
            BalanceOwed = ordered.Count == 0 ? 0 : ordered[^1].Entry.BalanceOwed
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
        var adjustments = subscription.FeatureAdjustments.Where(adjustment => adjustment.Status != FeatureAdjustmentStatus.Cancelled).ToList();
        return new OrganizationSubscriptionDto
        {
            Id = subscription.Id,
            Status = subscription.Status,
            CancellationReason = subscription.CancellationReason,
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

    // Every application, in the plan or not: each one can be linked on its own.
    private async Task<List<OrganizationApplicationDto>> ListApplicationsAsync(Organization organization, TenantSubscription? subscription)
    {
        var all = await _applications.GetListBySpec(new ApplicationSpecification { IsActive = true });
        return all.Select(application =>
        {
            var link = organization.Applications.FirstOrDefault(item => item.ApplicationId == application.Id && item.IsActive);
            return new OrganizationApplicationDto
            {
                ApplicationId = application.Id,
                Name = application.Name,
                InPlan = subscription?.PlanApplications.Any(item => item.ApplicationId == application.Id && item.Features.Any(feature => feature.IsEnabled)) == true,
                CanLink = application.Id == Applications.SuitesId,
                ExternalOrganizationId = NullIfEmpty(link?.ExternalOrganizationId),
                LinkedAt = link?.ProvisionedAt,
                SyncedAt = link?.SyncedAt,
                SyncFailedAt = link?.SyncFailedAt
            };
        }).ToList();
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    internal sealed record GatewayLabel(Guid Id, string Code, string Name);

    // A handful of rows, read once per list.
    internal Task<List<GatewayLabel>> GetGatewaysAsync()
        => _gateways.GetListBySpec(new GatewaySpecification(), gateway => new GatewayLabel(gateway.Id, gateway.Code, gateway.Name));

    internal static void FilterByGateway(InvoiceSpecification specification, IReadOnlyCollection<GatewayLabel> gateways)
    {
        if (specification.GatewayCodes is { Count: > 0 } codes)
            specification.GatewayIds = gateways.Where(gateway => codes.Contains(gateway.Code, StringComparer.OrdinalIgnoreCase)).Select(gateway => gateway.Id).ToList();
    }

    internal static void ShowGateways(IEnumerable<OrganizationInvoiceDto> invoices, IReadOnlyCollection<GatewayLabel> gateways)
    {
        foreach (var invoice in invoices)
        {
            var gateway = gateways.FirstOrDefault(item => item.Id == invoice.GatewayId);
            invoice.GatewayCode = gateway?.Code ?? string.Empty;
            invoice.GatewayName = gateway?.Name ?? string.Empty;
        }
    }

    internal static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };
}
