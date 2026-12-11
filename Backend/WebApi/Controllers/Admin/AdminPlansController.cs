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
public class AdminPlansController : BaseController
{
    private readonly PlanService _plans;

    public AdminPlansController(PlanService plans, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _plans = plans;
    }

    [HttpPost("plans/list")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PaginatedResponse<PlanDto>> List([FromBody] PaginationRequest? request)
        => _plans.GetList(request);

    [HttpGet("plans/{id:guid}")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PlanDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _plans.Get(id, cancellationToken);

    [HttpPost("plans")]
    [RequiredPermissions(Permissions.PlansCreate)]
    public Task<PlanDetailsDto> Create([FromBody] SavePlanRequest request, CancellationToken cancellationToken)
        => _plans.Create(request, cancellationToken);

    [HttpPut("plans/{id:guid}")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanDetailsDto> Update(Guid id, [FromBody] SavePlanRequest request, CancellationToken cancellationToken)
        => _plans.Update(id, request, cancellationToken);

    // Applications and features for the applications step.
    [HttpGet("plans/catalog")]
    [RequiredPermissions(Permissions.PlansRead, Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<List<PlanCatalogApplicationDto>> ApplicationsWithFeatures(CancellationToken cancellationToken)
        => _plans.GetApplicationsWithFeatures(cancellationToken);

    [HttpGet("plans/{id:guid}/applications")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PlanApplicationsDto> PlanApplications(Guid id, CancellationToken cancellationToken)
        => _plans.GetPlanApplications(id, cancellationToken);

    [HttpPut("plans/{id:guid}/applications")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanApplicationsDto> SavePlanApplications(Guid id, [FromBody] SavePlanApplicationsRequest request, CancellationToken cancellationToken)
        => _plans.SavePlanApplications(id, request, cancellationToken);

    [HttpGet("plans/name-taken")]
    [RequiredPermissions(Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<PlanNameTakenDto> IsNameUsed([FromQuery] string? name, [FromQuery] Guid? exceptId, CancellationToken cancellationToken)
        => _plans.IsNameUsed(name, exceptId, cancellationToken);

    [HttpGet("plans/code-taken")]
    [RequiredPermissions(Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<PlanCodeTakenDto> IsCodeUsed([FromQuery] string? code, [FromQuery] Guid? exceptId, CancellationToken cancellationToken)
        => _plans.IsCodeUsed(code, exceptId, cancellationToken);
}
