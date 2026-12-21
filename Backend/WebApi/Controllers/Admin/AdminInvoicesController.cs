using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin/invoices")]
public class AdminInvoicesController : BaseController
{
    private readonly InvoiceReadService _invoices;
    private readonly PaymentService _payments;
    private readonly InvoiceActionService _actions;
    private readonly InvoiceEmailService _emails;

    public AdminInvoicesController(InvoiceReadService invoices, PaymentService payments, InvoiceActionService actions, InvoiceEmailService emails, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _invoices = invoices;
        _payments = payments;
        _actions = actions;
        _emails = emails;
    }

    [HttpPost("list")]
    [RequiredPermissions(Permissions.InvoicesRead)]
    public Task<PaginatedResponse<AdminInvoiceListItemDto>> List([FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _invoices.GetList(request, cancellationToken);

    [HttpGet("{id:guid}")]
    [RequiredPermissions(Permissions.InvoicesRead)]
    public Task<AdminInvoiceDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _invoices.Get(id, cancellationToken);

    [HttpGet("{id:guid}/pdf")]
    [RequiredPermissions(Permissions.InvoicesRead)]
    public async Task<IActionResult> Pdf(Guid id, CancellationToken cancellationToken)
    {
        var pdf = await _invoices.GetPdf(id, cancellationToken);
        return File(pdf.Content, pdf.ContentType, pdf.FileName);
    }

    [HttpGet("{id:guid}/receipt")]
    [RequiredPermissions(Permissions.InvoicesRead)]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken cancellationToken)
    {
        var receipt = await _invoices.GetReceipt(id, cancellationToken);
        return File(receipt.Content, receipt.ContentType, receipt.FileName);
    }

    [HttpGet("{id:guid}/payment-options")]
    [RequiredPermissions(Permissions.PaymentsRecord)]
    public Task<RecordPaymentOptionsDto> PaymentOptions(Guid id, [FromQuery] DateOnly? paymentDate, CancellationToken cancellationToken)
        => _payments.GetOptions(id, paymentDate, cancellationToken);

    [HttpPost("{id:guid}/extend-due-date")]
    [RequiredPermissions(Permissions.InvoicesExtendDueDate)]
    public Task ExtendDueDate(Guid id, [FromBody] ExtendDueDateRequest request, CancellationToken cancellationToken)
        => _actions.ExtendDueDate(id, request, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<CancelInvoiceResultDto> Cancel(Guid id, [FromBody] CancelInvoiceRequest request, CancellationToken cancellationToken)
        => _actions.Cancel(id, request, cancellationToken);

    [HttpPost("{id:guid}/payments")]
    [RequiredPermissions(Permissions.PaymentsRecord)]
    public async Task RecordPayment(Guid id, [FromForm] RecordPaymentRequest request, IFormFile? receipt, CancellationToken cancellationToken)
    {
        await using var content = receipt?.OpenReadStream();
        var upload = receipt == null ? null : new FileUpload(receipt.FileName, content!);
        await _payments.Record(id, request, upload, cancellationToken);
    }

    [HttpPost("{id:guid}/resend-email")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<ResendInvoiceEmailResultDto> ResendEmail(Guid id, CancellationToken cancellationToken)
        => _emails.Resend(id, cancellationToken);
}
