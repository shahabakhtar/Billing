using Billing.Application.DTO;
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

    public AdminOrganizationsController(OrganizationService organizations, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _organizations = organizations;
    }

    [HttpGet("organizations/plan-options")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<OrganizationPlanOptionsDto> PlanOptions([FromQuery] string? countryCode, CancellationToken cancellationToken)
        => _organizations.GetPlanOptions(countryCode, cancellationToken);

    [HttpPost("organizations")]
    [RequiredPermissions(Permissions.OrganizationsCreate)]
    public Task<CreatedOrganizationDto> Create([FromBody] CreateOrganizationRequest request, CancellationToken cancellationToken)
        => _organizations.Create(request, cancellationToken);
}
