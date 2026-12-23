using Billing.Application.AppJobs;
using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin")]
public class AdminOrganizationsController : BaseController
{
    private readonly OrganizationService _organizations;
    private readonly OrganizationReadService _reads;
    private readonly ChoosePlanService _choosePlan;
    private readonly ExtrasPurchaseService _extras;
    private readonly SuitesLinkService _suitesLink;
    private readonly SuitesSetupService _suitesSetup;

    public AdminOrganizationsController(
        OrganizationService organizations, OrganizationReadService reads, ChoosePlanService choosePlan, ExtrasPurchaseService extras,
        SuitesLinkService suitesLink, SuitesSetupService suitesSetup, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _suitesLink = suitesLink;
        _suitesSetup = suitesSetup;
        _organizations = organizations;
        _reads = reads;
        _choosePlan = choosePlan;
        _extras = extras;
    }

    [HttpPost("organizations/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<PaginatedResponse<OrganizationListItemDto>> List([FromBody] PaginationRequest? request)
        => _reads.GetList(request);

    [HttpGet("organizations/{id:guid}")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _reads.Get(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/invoices/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<PaginatedResponse<OrganizationInvoiceDto>> Invoices(Guid id, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _reads.GetInvoices(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/invoices/{invoiceId:guid}/pdf")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public async Task<IActionResult> InvoicePdf(Guid id, Guid invoiceId, CancellationToken cancellationToken)
    {
        var pdf = await _reads.GetInvoicePdf(id, invoiceId, cancellationToken);
        return File(pdf.Content, pdf.ContentType, pdf.FileName);
    }

    [HttpPost("organizations/{id:guid}/ledger/list")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationLedgerDto> Ledger(Guid id, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _reads.GetLedger(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/invoices/{invoiceId:guid}")]
    [RequiredPermissions(Permissions.OrganizationsRead)]
    public Task<OrganizationInvoiceDetailsDto> Invoice(Guid id, Guid invoiceId, CancellationToken cancellationToken)
        => _reads.GetInvoice(id, invoiceId, cancellationToken);

    [HttpGet("organizations/owner-email")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<OwnerEmailCheckDto> CheckOwnerEmail([FromQuery] string? email, CancellationToken cancellationToken)
        => _reads.CheckOwnerEmail(email, cancellationToken);

    [HttpPost("organizations/plan-options/list")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<OrganizationPlanOptionsDto> PlanOptions([FromQuery] string? countryCode, [FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _organizations.GetPlanOptions(countryCode, request, cancellationToken);

    [HttpPost("organizations")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<CreatedOrganizationDto> Create([FromBody] CreateOrganizationRequest request, CancellationToken cancellationToken)
        => _organizations.Create(request, cancellationToken);

    [HttpPost("organizations/{id:guid}/choose-plan/fit-check")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<FitCheckResultDto> CheckPlanFit(Guid id, [FromBody] FitCheckRequest request, CancellationToken cancellationToken)
        => _choosePlan.CheckFit(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/choose-plan/unused-amount")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<UnusedAmountPreviewDto> PreviewUnusedAmount(Guid id, CancellationToken cancellationToken)
        => _choosePlan.PreviewUnusedAmount(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/choose-plan")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<ChoosePlanResultDto> ChoosePlan(Guid id, [FromBody] ChoosePlanRequest request, CancellationToken cancellationToken)
        => _choosePlan.Choose(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/extras")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<ExtrasOptionsDto> GetExtrasOptions(Guid id, CancellationToken cancellationToken)
        => _extras.GetOptions(id, cancellationToken);

    [HttpPost("organizations/{id:guid}/extras")]
    [RequiredPermissions(Permissions.InvoicesCreate)]
    public Task<BuyExtrasResultDto> BuyExtras(Guid id, [FromBody] BuyExtrasRequest request, CancellationToken cancellationToken)
        => _extras.Buy(id, request, cancellationToken);

    [HttpGet("organizations/{id:guid}/suites/organizations")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<SuitesOrganizationListDto> SuitesOrganizations(Guid id, [FromQuery] SuitesOrganizationsRequest request, CancellationToken cancellationToken)
        => _suitesLink.GetSuitesOrganizations(id, request, cancellationToken);

    /// <summary>Without suitesOrganizationId, the usage of the Suits organization this one is linked to.</summary>
    [HttpGet("organizations/{id:guid}/suites/usage")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<SuitesUsageDto> SuitesUsage(Guid id, [FromQuery] string? suitesOrganizationId, CancellationToken cancellationToken)
        => _suitesLink.GetUsage(id, suitesOrganizationId, cancellationToken);

    [HttpPost("organizations/{id:guid}/suites/link")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<SuitesSyncResultDto> LinkSuites(Guid id, [FromBody] SuitesLinkRequest request, CancellationToken cancellationToken)
        => _suitesLink.Link(id, request, cancellationToken);

    [HttpPost("organizations/{id:guid}/suites/sync")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<SuitesSyncResultDto> SyncSuites(Guid id, CancellationToken cancellationToken)
        => _suitesLink.Sync(id, cancellationToken);

    /// <summary>Queues the Company Suits setup again, when it failed after the organization was created.</summary>
    [HttpPost("organizations/{id:guid}/suites/setup")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task SetUpSuites(Guid id)
        => _suitesSetup.QueueAgainAsync(id);
}
