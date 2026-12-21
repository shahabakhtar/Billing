using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Admin actions on an unpaid first or renewal invoice, only until its due date: give the customer more time, or
/// cancel it and either issue a replacement or end the subscription. An admin can never make a subscription Active.
/// </summary>
public sealed class InvoiceActionService
{
    public const int MaxReasonLength = 1000;
    public const string NotChangeableMessage = "Only an unpaid first or renewal invoice can be changed.";
    public const string NotCancellableMessage = "Only an unpaid first, renewal or extras invoice can be cancelled.";
    public const string ChangedMessage = "This invoice changed while you were working on it. Reload and try again.";
    public const string AlreadyExtendedMessage = "The due date of this billing period was already extended.";
    public const string CashOnlyMessage = "Only cash and bank transfer invoices can be replaced.";

    private readonly IInvoiceRepository _invoices;
    private readonly IInvoiceExtensionRepository _extensions;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IGatewayRepository _gateways;
    private readonly IOrganizationRepository _organizations;
    private readonly ICompanyProfileRepository _company;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public InvoiceActionService(
        IInvoiceRepository invoices, IInvoiceExtensionRepository extensions, ISubscriptionRepository subscriptions,
        IGatewayRepository gateways, IOrganizationRepository organizations, ICompanyProfileRepository company,
        ICurrentUser currentUser, TimeProvider clock)
    {
        _invoices = invoices;
        _extensions = extensions;
        _subscriptions = subscriptions;
        _gateways = gateways;
        _organizations = organizations;
        _company = company;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task ExtendDueDate(Guid invoiceId, ExtendDueDateRequest request, CancellationToken cancellationToken = default)
    {
        var (invoice, subscription) = await GetChangeableInvoice(invoiceId);
        var reason = CheckReason(request.Reason);
        var today = BillingPeriod.Today(_clock);
        if (today > invoice.DueOn)
            throw new UserVisibleException(InvoiceDueDates.PassedMessage, showToast: true);
        if (InvoiceDueDates.CheckExtension(invoice.DueOn, invoice.OriginalDueOn, request.Days, today) is { } error)
            throw Refuse("Days", error);
        if (await _extensions.AnyBySpec(new InvoiceExtensionSpecification
            {
                TenantSubscriptionId = invoice.TenantSubscriptionId,
                PeriodStart = invoice.PeriodStart,
                IgnoreQueryFilters = true
            }))
            throw Refuse("Days", AlreadyExtendedMessage);

        var now = _clock.GetUtcNow().UtcDateTime;
        var newDueOn = invoice.DueOn.AddDays(request.Days);
        _subscriptions.TrackNew([new InvoiceDueDateExtension
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            TenantSubscriptionId = invoice.TenantSubscriptionId,
            PeriodStart = invoice.PeriodStart,
            OldDueOn = invoice.DueOn,
            NewDueOn = newDueOn,
            Reason = reason,
            ExtendedBy = _currentUser.UserId ?? throw new UnauthorizedAccessException(),
            ExtendedAt = now
        }]);
        MoveTrialEnd(invoice, subscription, newDueOn, now);
        invoice.DueOn = newDueOn;

        // A payment recorded in the same moment wins.
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            throw new UserVisibleException(ChangedMessage, showToast: true);
    }

    /// <summary>An Extras invoice is cancelled on its own, with only a reason: the subscription carries on and the choice is ignored.</summary>
    public async Task<CancelInvoiceResultDto> Cancel(Guid invoiceId, CancelInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var (invoice, subscription) = await GetChangeableInvoice(invoiceId, alsoExtras: true);
        var reason = CheckReason(request.Reason);
        var now = _clock.GetUtcNow().UtcDateTime;
        if (BillingPeriod.Today(_clock) > invoice.DueOn)
            throw new UserVisibleException(InvoiceDueDates.PassedMessage, showToast: true);

        if (invoice.Kind == InvoiceKind.Extras)
        {
            CancelInvoice(invoice, reason, now);
            subscription.CancelWaitingExtras(invoice.Id, now);
            if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
                throw new UserVisibleException(ChangedMessage, showToast: true);
            return new CancelInvoiceResultDto();
        }

        if (request.Choice == InvoiceCancelChoice.CancelSubscription)
        {
            CancelInvoice(invoice, reason, now);
            subscription.Cancel(SubscriptionCancellationReason.StoppedByAdmin, now);
            CancelWaitingExtras(subscription, invoice, now);
            if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
                throw new UserVisibleException(ChangedMessage, showToast: true);
            return new CancelInvoiceResultDto();
        }

        await EnsureCash(invoice);
        if (request.DueOn is not { } dueOn)
            throw Refuse("DueOn", "Choose a due date for the new invoice.");
        if (InvoiceDueDates.CheckReplacementDueDate(invoice.DueOn, invoice.OriginalDueOn, dueOn) is { } error)
            throw Refuse("DueOn", error);

        var organization = await _organizations.GetBySpec(
            new OrganizationSpecification { Id = invoice.TenantId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", invoice.TenantId);
        var company = await _company.GetProfileAsync(cancellationToken);
        var parties = InvoiceParties.For(company, organization, organization.Detail!.Country?.Name, organization.Detail.OwnerUser?.Email ?? string.Empty);

        // The cancelled invoice is saved first: only one unpaid renewal invoice may exist for a billing period.
        using var transaction = _invoices.BeginTransaction();
        CancelInvoice(invoice, reason, now);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            throw new UserVisibleException(ChangedMessage, showToast: true);

        var replacement = Replace(invoice, parties, dueOn, now);
        replacement.Number = InvoiceNumber.Format(now.Year, await _invoices.NextNumberAsync(now.Year, cancellationToken));
        foreach (var extra in subscription.FeatureAdjustments.Where(extra =>
                     extra.BillingInvoiceId == invoice.Id && extra.Status != FeatureAdjustmentStatus.Cancelled))
            extra.BillingInvoiceId = replacement.Id;
        MoveTrialEnd(invoice, subscription, dueOn, now);
        _subscriptions.TrackNew([replacement]);
        if (!await _subscriptions.TrySaveChangesAsync(cancellationToken))
            throw new UserVisibleException(ChangedMessage, showToast: true);
        await transaction.CommitAsync(cancellationToken);
        return new CancelInvoiceResultDto { NewInvoiceId = replacement.Id, NewInvoiceNumber = replacement.Number };
    }

    private async Task<(BillingInvoice Invoice, TenantSubscription Subscription)> GetChangeableInvoice(Guid invoiceId, bool alsoExtras = false)
    {
        var invoice = await _invoices.GetBySpec(
            new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true, IncludeLines = true, AsNoTracking = false })
            ?? throw new NotFoundException("Invoice", invoiceId);
        var message = alsoExtras ? NotCancellableMessage : NotChangeableMessage;
        var changeable = invoice.Kind is InvoiceKind.First or InvoiceKind.Renewal || (alsoExtras && invoice.Kind == InvoiceKind.Extras);
        if (invoice.Status is not (InvoiceStatus.Open or InvoiceStatus.Overdue) || !changeable)
            throw new UserVisibleException(message, showToast: true);

        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            Id = invoice.TenantSubscriptionId,
            IgnoreQueryFilters = true,
            IncludeExtras = true,
            AsNoTracking = false
        });
        if (subscription is not { IsCurrent: true })
            throw new UserVisibleException(message, showToast: true);
        return (invoice, subscription);
    }

    private async Task EnsureCash(BillingInvoice invoice)
    {
        var gateway = invoice.BillingGatewayId is { } gatewayId
            ? await _gateways.GetBySpec(new GatewaySpecification { Id = gatewayId })
            : null;
        if (gateway is not { IsCash: true })
            throw new UserVisibleException(CashOnlyMessage, showToast: true);
    }

    // The trial of a first invoice ends on its due date, so the two move together.
    private static void MoveTrialEnd(BillingInvoice invoice, TenantSubscription subscription, DateOnly newDueOn, DateTime now)
    {
        if (invoice.Kind != InvoiceKind.First || subscription.TrialEndsAt == null)
            return;
        subscription.TrialEndsAt = newDueOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        subscription.UpdatedAt = now;
    }

    private void CancelInvoice(BillingInvoice invoice, string reason, DateTime now)
    {
        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAt = now;
        invoice.CancelledBy = _currentUser.UserId;
        invoice.StatusReason = reason;
    }

    private static void CancelWaitingExtras(TenantSubscription subscription, BillingInvoice invoice, DateTime now)
    {
        foreach (var extra in subscription.FeatureAdjustments.Where(extra =>
                     extra.BillingInvoiceId == invoice.Id && extra.Status != FeatureAdjustmentStatus.Cancelled))
        {
            extra.Status = FeatureAdjustmentStatus.Cancelled;
            extra.CancelledAt = now;
        }
    }

    // Same period, plan, price and lines; only the parties are read again. It keeps the first invoice's original due date.
    private static BillingInvoice Replace(BillingInvoice old, InvoiceParties parties, DateOnly dueOn, DateTime now)
    {
        var id = Guid.NewGuid();
        return new BillingInvoice
        {
            Id = id,
            TenantId = old.TenantId,
            TenantSubscriptionId = old.TenantSubscriptionId,
            BillingPlanVersionId = old.BillingPlanVersionId,
            BillingPlanPriceId = old.BillingPlanPriceId,
            BillingGatewayId = old.BillingGatewayId,
            Kind = old.Kind,
            Status = InvoiceStatus.Open,
            Currency = old.Currency,
            Total = old.Total,
            PlanNameSnapshot = old.PlanNameSnapshot,
            VersionNumberSnapshot = old.VersionNumberSnapshot,
            RegionCodeSnapshot = old.RegionCodeSnapshot,
            IntervalSnapshot = old.IntervalSnapshot,
            SellerName = parties.SellerName,
            SellerAddress = parties.SellerAddress,
            SellerEmail = parties.SellerEmail,
            PayerName = parties.PayerName,
            PayerAddress = parties.PayerAddress,
            PayerEmail = parties.PayerEmail,
            PeriodStart = old.PeriodStart,
            PeriodEnd = old.PeriodEnd,
            IssuedAt = now,
            DueOn = dueOn,
            OriginalDueOn = old.OriginalDueOn,
            ReplacesInvoiceId = old.Id,
            ExternalInvoiceId = string.Empty,
            Lines = old.Lines.Select(line => new BillingInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = line.TenantId,
                BillingInvoiceId = id,
                LineType = line.LineType,
                ApplicationId = line.ApplicationId,
                ApplicationFeatureId = line.ApplicationFeatureId,
                Description = line.Description,
                Quantity = line.Quantity,
                UnitAmount = line.UnitAmount,
                LineTotal = line.LineTotal,
                PeriodStart = line.PeriodStart,
                PeriodEnd = line.PeriodEnd,
                SortOrder = line.SortOrder,
                TenantFeatureAdjustmentId = line.TenantFeatureAdjustmentId
            }).ToList()
        };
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
}
