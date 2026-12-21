using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>Invoices of every organization, with their payments, for admins.</summary>
public sealed class InvoiceReadService
{
    private readonly IInvoiceRepository _invoices;
    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPaymentRepository _payments;
    private readonly IInvoiceExtensionRepository _extensions;
    private readonly IGatewayRepository _gateways;
    private readonly TimeProvider _clock;
    private readonly IUserRepository _users;
    private readonly OrganizationReadService _organizationReads;
    private readonly FileService _files;
    private readonly IEmailOutboxRepository _emailLog;

    public InvoiceReadService(
        IInvoiceRepository invoices, IOrganizationRepository organizations, ISubscriptionRepository subscriptions,
        IPaymentRepository payments, IInvoiceExtensionRepository extensions, IGatewayRepository gateways, IUserRepository users,
        OrganizationReadService organizationReads, FileService files, IEmailOutboxRepository emailLog, TimeProvider clock)
    {
        _invoices = invoices;
        _organizations = organizations;
        _subscriptions = subscriptions;
        _payments = payments;
        _extensions = extensions;
        _gateways = gateways;
        _clock = clock;
        _users = users;
        _organizationReads = organizationReads;
        _files = files;
        _emailLog = emailLog;
    }

    // The search matches the invoice number, or the organization's name, slug or owner email.
    public async Task<PaginatedResponse<AdminInvoiceListItemDto>> GetList(PaginationRequest? request, CancellationToken cancellationToken = default)
    {
        var specification = new InvoiceSpecification
        {
            IgnoreQueryFilters = true,
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SortBy = request?.SortBy ?? "",
            SortDescending = !string.Equals(request?.SortMode, "asc", StringComparison.OrdinalIgnoreCase)
        };
        specification.BindFilters(request?.Filters);
        var gateways = await _organizationReads.GetGatewaysAsync();
        OrganizationReadService.FilterByGateway(specification, gateways);
        if (specification.SearchTerm != null)
            specification.SearchTenantIds = await _organizations.GetListBySpec(
                new OrganizationSpecification { IgnoreQueryFilters = true, SearchTerm = specification.SearchTerm },
                organization => organization.Id);

        var page = await _invoices.GetPaginatedListBySpec(specification, OrganizationReadService.Page(request), invoice => new AdminInvoiceListItemDto
        {
            Id = invoice.Id,
            OrganizationId = invoice.TenantId,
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
        OrganizationReadService.ShowGateways(page.Items, gateways);

        var organizationIds = page.Items.Select(item => item.OrganizationId).Distinct().ToList();
        var names = (await _organizations.GetListBySpec(
                new OrganizationSpecification { IgnoreQueryFilters = true, Ids = organizationIds },
                organization => new { organization.Id, organization.Name }))
            .ToDictionary(organization => organization.Id, organization => organization.Name);
        foreach (var item in page.Items)
        {
            item.OrganizationName = names.GetValueOrDefault(item.OrganizationId) ?? "";
            item.PeriodLastDay = BillingPeriod.LastDay(item.PeriodLastDay);
            item.PayableUntil = BillingPeriod.PayableUntil(item.DueOn);
        }
        return page;
    }

    public async Task<AdminInvoiceDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
    {
        var found = await Find(id);
        var organizationName = await _organizations.GetBySpec(
            new OrganizationSpecification { Id = found.OrganizationId, IgnoreQueryFilters = true }, organization => organization.Name);
        var status = await _subscriptions.GetBySpec(
            new SubscriptionSpecification { Id = found.SubscriptionId, IgnoreQueryFilters = true }, subscription => subscription.Status);
        return new AdminInvoiceDetailsDto
        {
            OrganizationId = found.OrganizationId,
            OrganizationName = organizationName ?? "",
            SubscriptionStatus = status,
            Invoice = await _organizationReads.GetInvoice(found.OrganizationId, id, cancellationToken),
            Payment = await GetPayment(id),
            DueDate = await GetDueDate(id),
            LastEmail = await _emailLog.GetBySpec(
                new EmailOutboxSpecification { AttachedInvoiceId = id, NewestFirst = true },
                email => new InvoiceEmailDto
                {
                    ToEmail = email.ToEmail,
                    ToName = email.ToName,
                    Status = email.Status,
                    QueuedAt = email.CreatedAt,
                    SentAt = email.SentAt,
                    LastError = email.LastError
                })
        };
    }

    private async Task<InvoiceDueDateDto> GetDueDate(Guid id)
    {
        var invoice = await _invoices.GetBySpec(
            new InvoiceSpecification { Id = id, IgnoreQueryFilters = true },
            item => new
            {
                item.TenantSubscriptionId, item.PeriodStart, item.Kind, item.Status, item.DueOn, item.OriginalDueOn, item.BillingGatewayId,
                item.ReplacesInvoiceId, item.StatusReason
            })
            ?? throw new NotFoundException("Invoice", id);
        var extension = await _extensions.GetBySpec(new InvoiceExtensionSpecification
        {
            TenantSubscriptionId = invoice.TenantSubscriptionId,
            PeriodStart = invoice.PeriodStart,
            IgnoreQueryFilters = true
        });
        var replacesNumber = invoice.ReplacesInvoiceId is { } replacesId
            ? await _invoices.GetBySpec(new InvoiceSpecification { Id = replacesId, IgnoreQueryFilters = true }, item => item.Number)
            : null;
        var replacedByNumber = await _invoices.GetBySpec(
            new InvoiceSpecification { ReplacesInvoiceId = id, IgnoreQueryFilters = true }, item => item.Number);
        var gateway = invoice.BillingGatewayId is { } gatewayId ? await _gateways.GetBySpec(new GatewaySpecification { Id = gatewayId }) : null;
        var unpaidInTime = invoice.Status is InvoiceStatus.Open or InvoiceStatus.Overdue && BillingPeriod.Today(_clock) <= invoice.DueOn;
        var canChange = unpaidInTime && invoice.Kind is InvoiceKind.First or InvoiceKind.Renewal;
        return new InvoiceDueDateDto
        {
            OriginalDueOn = invoice.OriginalDueOn,
            LatestDueOn = InvoiceDueDates.Latest(invoice.OriginalDueOn),
            CanChange = canChange,
            CanCancel = canChange || (unpaidInTime && invoice.Kind == InvoiceKind.Extras),
            CanReissue = canChange && gateway is { IsCash: true },
            IsExtended = extension != null,
            ExtendedDays = extension == null ? 0 : extension.NewDueOn.DayNumber - extension.OldDueOn.DayNumber,
            ExtensionReason = extension?.Reason,
            ReplacesNumber = replacesNumber,
            ReplacedByNumber = replacedByNumber,
            CancelReason = invoice.Status == InvoiceStatus.Cancelled ? invoice.StatusReason : null
        };
    }

    public async Task<EmailAttachment> GetPdf(Guid id, CancellationToken cancellationToken = default)
        => await _organizationReads.GetInvoicePdf((await Find(id)).OrganizationId, id, cancellationToken);

    public async Task<FileDownload> GetReceipt(Guid id, CancellationToken cancellationToken = default)
    {
        var payment = await _payments.GetBySpec(SucceededPayment(id), item => new { item.TenantId, item.AttachmentFileId });
        if (payment?.AttachmentFileId is not { } fileId)
            throw new NotFoundException("File not found.");
        return await _files.OpenAsync(fileId, payment.TenantId, cancellationToken);
    }

    private async Task<InvoicePaymentDto?> GetPayment(Guid invoiceId)
    {
        var specification = SucceededPayment(invoiceId);
        specification.IncludeAttachment = true;
        var payment = await _payments.GetBySpec(specification);
        if (payment == null)
            return null;

        var recorder = payment.RecordedBy is { } userId
            ? await _users.GetBySpec(new UserSpecification { Ids = [userId], IgnoreQueryFilters = true },
                user => user.FirstName + " " + user.LastName)
            : null;
        return new InvoicePaymentDto
        {
            Amount = payment.Amount,
            Currency = payment.Currency,
            PaidAt = payment.PaidAt ?? payment.CreatedAt,
            Reference = payment.ExternalPaymentId,
            Notes = payment.Notes,
            RecordedByName = recorder,
            RecordedAt = payment.CreatedAt,
            Receipt = payment.Attachment == null ? null : new InvoiceReceiptDto
            {
                FileName = payment.Attachment.Title,
                ContentType = payment.Attachment.ContentType,
                SizeBytes = payment.Attachment.SizeBytes
            }
        };
    }

    private static PaymentSpecification SucceededPayment(Guid invoiceId)
        => new() { InvoiceIds = [invoiceId], Status = PaymentStatus.Succeeded, IgnoreQueryFilters = true };

    private async Task<(Guid OrganizationId, Guid SubscriptionId)> Find(Guid id)
    {
        var invoice = await _invoices.GetBySpec(
            new InvoiceSpecification { Id = id, IgnoreQueryFilters = true },
            item => new { item.TenantId, item.TenantSubscriptionId })
            ?? throw new NotFoundException("Invoice", id);
        return (invoice.TenantId, invoice.TenantSubscriptionId);
    }
}
