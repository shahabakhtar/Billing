using Billing.Application.DTO.Invoices;
using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Billing.WebApi.Controllers;

/// <summary>Public endpoints for the customer-facing payment flow. No auth — the invoice UUID is the access token.</summary>
[ApiController]
[Route("api/invoices")]
[EnableRateLimiting(RateLimitingService.PublicPaymentPolicy)]
[AllowAnonymous]
public class InvoicePaymentController : BaseController
{
    private readonly PolarPaymentService _polar;

    public InvoicePaymentController(PolarPaymentService polar, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _polar = polar;
    }

    [HttpGet("{id:guid}/payment-page")]
    public Task<PublicInvoiceDto> GetPaymentPage(Guid id, CancellationToken cancellationToken)
        => _polar.GetPublicInvoiceAsync(id, cancellationToken);

    [HttpPost("{id:guid}/checkout")]
    public async Task<IActionResult> CreateCheckout(Guid id, CancellationToken cancellationToken)
    {
        var url = await _polar.CreateCheckoutSessionAsync(id, cancellationToken);
        return Ok(new { url });
    }
}
