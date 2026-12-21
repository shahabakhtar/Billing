using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Files;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Records a cash or bank transfer payment of a first, renewal or plan change invoice, always in full. A first invoice
/// starts its period on the payment date, ends the trial that day and makes its extras usable. A renewal paid by its due
/// date keeps its dates; paid later, its cycle restarts on the payment date. A plan change invoice's subscription is
/// already current when it is created, so paying it is no different from paying any other first invoice. It cannot be
/// undone.
/// </summary>
public sealed class PaymentService
{
    public const int MaxReferenceLength = 200;
    public const int MaxNotesLength = 2000;
    public const string ReferenceUsedMessage = "This reference number is already on another payment.";
    public const string AlreadyPaidMessage = "This invoice is already paid.";
    public const string NotPayableMessage = "This invoice can no longer be paid.";
    public const string ChangedMessage = "This invoice changed while you were recording the payment. Reload and try again.";

    private readonly IInvoiceRepository _invoices;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPaymentRepository _payments;
    private readonly IGatewayRepository _gateways;
    private readonly IOrganizationRepository _organizations;
    private readonly ICompanyProfileRepository _company;
    private readonly IEmailService _emails;
    private readonly FileService _files;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public PaymentService(
        IInvoiceRepository invoices, ISubscriptionRepository subscriptions, IPaymentRepository payments, IGatewayRepository gateways,
        IOrganizationRepository organizations, ICompanyProfileRepository company, IEmailService emails, FileService files,
        ICurrentUser currentUser, TimeProvider clock)
    {
        _invoices = invoices;
        _subscriptions = subscriptions;
        _payments = payments;
        _gateways = gateways;
        _organizations = organizations;
        _company = company;
        _emails = emails;
        _files = files;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<RecordPaymentOptionsDto> GetOptions(Guid invoiceId, DateOnly? paymentDate, CancellationToken cancellationToken = default)
    {
        var (invoice, subscription) = await GetPayableInvoice(invoiceId);
        var organization = await GetOrganization(invoice.TenantId);
        var owner = organization.Detail?.OwnerUser;

        var earliest = await FirstIssuedOn(invoice);
        var latest = BillingPeriod.PayableUntil(invoice.DueOn);
        var today = BillingPeriod.Today(_clock);
        if (today < latest)
            latest = today;
        var date = paymentDate is { } chosen && chosen >= earliest && chosen <= latest ? chosen : latest;
        var period = invoice.PeriodWhenPaidOn(date);

        return new RecordPaymentOptionsDto
        {
            InvoiceId = invoice.Id,
            Number = invoice.Number,
            Kind = invoice.Kind,
            OrganizationName = organization.Name,
            Currency = invoice.Currency,
            Amount = invoice.Total,
            Interval = invoice.IntervalSnapshot,
            EarliestDate = earliest,
            LatestDate = latest,
            PaymentDate = date,
            PeriodStart = period.Start,
            PeriodLastDay = BillingPeriod.LastDay(period.End),
            EndsTrial = EndsTrial(subscription, date),
            Extras = ExtrasText(subscription, PendingExtras(subscription, invoice)),
            OwnerName = owner == null ? "" : $"{owner.FirstName} {owner.LastName}".Trim()
        };
    }

    public async Task Record(Guid invoiceId, RecordPaymentRequest request, FileUpload? receipt, CancellationToken cancellationToken = default)
    {
        var (invoice, subscription) = await GetPayableInvoice(invoiceId);
        var reference = NullIfEmpty(request.Reference);
        var notes = NullIfEmpty(request.Notes);
        var paidOn = CheckRequest(request.PaymentDate, reference, notes, invoice, await FirstIssuedOn(invoice));
        if (reference != null && await _payments.AnyBySpec(new PaymentSpecification
            {
                BillingGatewayId = invoice.BillingGatewayId!.Value,
                ExternalPaymentId = reference,
                IgnoreQueryFilters = true
            }))
            throw Refuse("Reference", ReferenceUsedMessage);

        var organization = await GetOrganization(invoice.TenantId);
        var company = await _company.GetProfileAsync(cancellationToken);
        var paidAt = paidOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var payment = new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            BillingGatewayId = invoice.BillingGatewayId!.Value,
            Amount = invoice.Total,
            Currency = invoice.Currency,
            Status = PaymentStatus.Succeeded,
            PaidAt = paidAt,
            ExternalPaymentId = reference,
            Notes = notes,
            RecordedBy = _currentUser.UserId
        };

        using var transaction = _payments.BeginTransaction();
        // Saving the file saves the context, so nothing else is changed before it.
        var file = receipt == null
            ? null
            : await _files.SaveForEntityAsync(receipt, AttachmentFolders.Payments, invoice.TenantId, payment.Id, "Receipt", cancellationToken);
        try
        {
            payment.AttachmentFileId = file?.Id;
            var trialEnded = EndsTrial(subscription, paidOn);
            var extrasText = ExtrasText(subscription, PendingExtras(subscription, invoice));
            // A renewal's extras are already active; paid late, their dates move with the cycle.
            var invoiceExtras = subscription.FeatureAdjustments
                .Where(extra => extra.BillingInvoiceId == invoice.Id && extra.Status != FeatureAdjustmentStatus.Cancelled).ToList();
            Apply(invoice, subscription, invoiceExtras, paidOn);
            await QueueEmail(organization, company, invoice, payment, trialEnded, extrasText);

            var result = await _payments.SaveRecordedAsync(payment, cancellationToken);
            if (result == PaymentSaveResult.ReferenceUsed)
                throw Refuse("Reference", ReferenceUsedMessage);
            if (result == PaymentSaveResult.InvoiceChanged)
                throw new UserVisibleException(ChangedMessage, showToast: true);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (file != null)
                await _files.DiscardAsync(file);
            throw;
        }
    }

    private async Task<(BillingInvoice Invoice, TenantSubscription Subscription)> GetPayableInvoice(Guid invoiceId)
    {
        var invoice = await _invoices.GetBySpec(
            new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true, IncludeLines = true, AsNoTracking = false })
            ?? throw new NotFoundException("Invoice", invoiceId);
        if (invoice.Status == InvoiceStatus.Paid)
            throw new UserVisibleException(AlreadyPaidMessage, showToast: true);
        if (invoice.Status is not (InvoiceStatus.Open or InvoiceStatus.Overdue))
            throw new UserVisibleException(NotPayableMessage, showToast: true);
        if (invoice.Kind is not (InvoiceKind.First or InvoiceKind.Renewal or InvoiceKind.PlanChange or InvoiceKind.Extras))
            throw new UserVisibleException("Payments can only be recorded on first, renewal, plan change and extras invoices for now.", showToast: true);

        var gateway = invoice.BillingGatewayId is { } gatewayId 
            ? await _gateways.GetBySpec(new GatewaySpecification { Id = gatewayId })
            : null;
        if (gateway is not { IsCash: true })
            throw new UserVisibleException("Only cash and bank transfer invoices are paid here.", showToast: true);

        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            Id = invoice.TenantSubscriptionId,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true,
            AsNoTracking = false
        });
        if (subscription is not { IsCurrent: true })
            throw new UserVisibleException(NotPayableMessage, showToast: true);
        return (invoice, subscription);
    }

    private DateOnly CheckRequest(DateOnly? paymentDate, string? reference, string? notes, BillingInvoice invoice, DateOnly earliest)
    {
        var errors = new List<(string Key, string Message)>();
        var dateError = paymentDate is { } date
            ? PaymentDates.Check(date, earliest,
                BillingPeriod.PayableUntil(invoice.DueOn), BillingPeriod.Today(_clock))
            : PaymentDates.RequiredMessage;
        if (dateError != null)
            errors.Add(("PaymentDate", dateError));
        if (reference?.Length > MaxReferenceLength)
            errors.Add(("Reference", $"The reference number can't be longer than {MaxReferenceLength} characters."));
        if (notes?.Length > MaxNotesLength)
            errors.Add(("Notes", $"Notes can't be longer than {MaxNotesLength} characters."));
        if (errors.Count > 0)
            throw new ModelValidationException(errors);
        return paymentDate!.Value;
    }

    private void Apply(BillingInvoice invoice, TenantSubscription subscription, IReadOnlyList<TenantFeatureAdjustment> extras, DateOnly paidOn)
    {
        var (periodStart, periodEnd) = invoice.PeriodWhenPaidOn(paidOn);
        var paidAt = paidOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAt = paidAt;
        invoice.PeriodStart = periodStart;
        invoice.PeriodEnd = periodEnd;
        foreach (var line in invoice.Lines.Where(line => line.PeriodStart != null))
        {
            line.PeriodStart = periodStart;
            line.PeriodEnd = periodEnd;
        }

        // Extras bought mid-period only add to the running period: they keep the days they were priced for.
        var isExtras = invoice.Kind == InvoiceKind.Extras;
        if (!isExtras)
            StartPeriod(subscription, periodStart, periodEnd, paidAt);

        foreach (var extra in extras)
        {
            extra.Status = FeatureAdjustmentStatus.Active;
            extra.EffectiveFrom = periodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            extra.EffectiveTo = periodEnd.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            if (isExtras)
                continue;
            extra.PeriodDays = BillingPeriod.DaysInPeriod(periodStart, periodEnd);
            extra.RemainingDays = extra.PeriodDays;
        }
    }

    private void StartPeriod(TenantSubscription subscription, DateOnly periodStart, DateOnly periodEnd, DateTime paidAt)
    {
        subscription.Status = SubscriptionStatus.Active;
        subscription.CurrentPeriodStart = periodStart;
        subscription.CurrentPeriodEnd = periodEnd;
        if (subscription.TrialEndsAt > paidAt)
            subscription.TrialEndsAt = paidAt;
        subscription.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
    }

    private async Task QueueEmail(
        Organization organization, CompanyProfile? company, BillingInvoice invoice, BillingInvoicePayment payment,
        bool trialEnded, string extras)
    {
        var owner = organization.Detail?.OwnerUser;
        if (owner == null)
            return;

        var companyAddress = company?.Address == null ? "" : company.Address.ToText(company.Address.Country?.Name);
        var email = new PaymentReceivedEmail(
            owner.FirstName,
            organization.Name,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(payment.Amount, payment.Currency),
            invoice.PeriodStart,
            payment.ExternalPaymentId,
            invoice.PeriodStart,
            BillingPeriod.LastDay(invoice.PeriodEnd),
            trialEnded,
            extras.Length == 0 ? null : $"The {extras} can now be used.",
            new WelcomeEmailCompany(company?.Name ?? "", company?.Email ?? "", company?.PhoneNumber ?? "", companyAddress));
        await _emails.QueueAsync(owner.Email, $"{owner.FirstName} {owner.LastName}".Trim(), email, invoice.Id);
    }

    // A replacement invoice is issued later than the bill the customer was first given, and a payment made before the
    // replacement was issued is still a payment of it.
    private async Task<DateOnly> FirstIssuedOn(BillingInvoice invoice)
    {
        var issuedAt = invoice.IssuedAt;
        var replacesId = invoice.ReplacesInvoiceId;
        while (replacesId is { } id)
        {
            var previous = await _invoices.GetBySpec(
                new InvoiceSpecification { Id = id, IgnoreQueryFilters = true },
                item => new { item.IssuedAt, item.ReplacesInvoiceId });
            if (previous == null)
                break;
            issuedAt = previous.IssuedAt;
            replacesId = previous.ReplacesInvoiceId;
        }
        return DateOnly.FromDateTime(issuedAt);
    }

    private async Task<Organization> GetOrganization(Guid id)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = id, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", id);

    // Judged by the date, not the status: a payment made during the trial may be recorded after the trial has ended.
    private static bool EndsTrial(TenantSubscription subscription, DateOnly paidOn)
        => subscription.TrialEndsAt > paidOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    private static List<TenantFeatureAdjustment> PendingExtras(TenantSubscription subscription, BillingInvoice invoice)
        => subscription.FeatureAdjustments
            .Where(extra => extra.BillingInvoiceId == invoice.Id && extra.Status == FeatureAdjustmentStatus.PendingPayment)
            .ToList();

    private static string ExtrasText(TenantSubscription subscription, IReadOnlyList<TenantFeatureAdjustment> extras)
        => string.Join(" and ", extras.Select(extra =>
        {
            var (application, feature) = subscription.PlanApplications
                .SelectMany(application => application.Features.Select(feature => (application, feature)))
                .First(pair => pair.feature.ApplicationFeatureId == extra.ApplicationFeatureId);
            return $"{extra.Quantity} extra {application.Application.Name} {SubscriptionPlanCopy.ExtraLabel(feature.ApplicationFeature)}";
        }));

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ModelValidationException Refuse(string key, string message) => new([(key, message)]);

    /// <summary>
    /// Records a successful online (Polar) payment. Called by the webhook handler after signature verification
    /// and idempotency check. The invoice must be Open or Overdue; the caller handles Paid (already done).
    /// </summary>
    internal async Task ApplyOnlinePaymentAsync(Guid invoiceId, Guid gatewayId, string externalOrderId, DateTime paidAt, CancellationToken ct = default)
    {
        var invoice = await _invoices.GetBySpec(
            new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true, IncludeLines = true, AsNoTracking = false })
            ?? throw new NotFoundException("Invoice", invoiceId);

        if (invoice.Status == InvoiceStatus.Paid)
            return; // idempotent

        if (invoice.Status is not (InvoiceStatus.Open or InvoiceStatus.Overdue))
            throw new UserVisibleException(NotPayableMessage, showToast: true);

        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            Id = invoice.TenantSubscriptionId,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true,
            AsNoTracking = false
        }) ?? throw new NotFoundException("Subscription", invoice.TenantSubscriptionId);

        var paidOn = DateOnly.FromDateTime(paidAt.ToUniversalTime());
        var invoiceExtras = subscription.FeatureAdjustments
            .Where(extra => extra.BillingInvoiceId == invoice.Id && extra.Status == FeatureAdjustmentStatus.PendingPayment)
            .ToList();

        var payment = new BillingInvoicePayment
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            BillingInvoiceId = invoice.Id,
            BillingGatewayId = gatewayId,
            Amount = invoice.Total,
            Currency = invoice.Currency,
            Status = PaymentStatus.Succeeded,
            CreatedAt = paidAt,
            PaidAt = paidAt,
            ExternalPaymentId = externalOrderId
        };

        var trialEnded = EndsTrial(subscription, paidOn);
        var extrasText = ExtrasText(subscription, invoiceExtras);
        Apply(invoice, subscription, invoiceExtras, paidOn);

        var organization = await GetOrganization(invoice.TenantId);
        var company = await _company.GetProfileAsync(ct);
        await QueueEmail(organization, company, invoice, payment, trialEnded, extrasText);

        using var transaction = _payments.BeginTransaction();
        var result = await _payments.SaveRecordedAsync(payment, ct);
        if (result == PaymentSaveResult.InvoiceChanged)
            return; // concurrent payment: ignore, it's already handled
        await transaction.CommitAsync(ct);
    }
}

