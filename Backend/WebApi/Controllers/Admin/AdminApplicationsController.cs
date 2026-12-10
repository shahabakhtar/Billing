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
public class AdminApplicationsController : BaseController
{
    private readonly ApplicationService _applications;

    public AdminApplicationsController(ApplicationService applications, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _applications = applications;
    }

    [HttpPost("applications/list")]
    [RequiredPermissions(Permissions.ApplicationsRead)]
    public Task<PaginatedResponse<ApplicationDto>> List([FromBody] PaginationRequest? request)
        => _applications.GetList(request);

    [HttpGet("applications/{id:guid}")]
    [RequiredPermissions(Permissions.ApplicationsRead)]
    public Task<ApplicationDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _applications.Get(id, cancellationToken);

    [HttpGet("applications/{id:guid}/features/{featureId:guid}/history")]
    [RequiredPermissions(Permissions.ApplicationsRead)]
    public Task<List<ApplicationFeatureHistoryDto>> History(Guid id, Guid featureId, CancellationToken cancellationToken)
        => _applications.GetFeatureHistory(id, featureId, cancellationToken);

    [HttpPut("applications/{id:guid}/features/{featureId:guid}/disable")]
    [RequiredPermissions(Permissions.ApplicationFeaturesDisable)]
    public Task<ApplicationDetailsDto> Disable(Guid id, Guid featureId, [FromBody] DisableFeatureRequest request, CancellationToken cancellationToken)
        => _applications.DisableFeature(id, featureId, request, cancellationToken);

    [HttpPut("applications/{id:guid}/features/{featureId:guid}/enable")]
    [RequiredPermissions(Permissions.ApplicationFeaturesDisable)]
    public Task<ApplicationDetailsDto> Enable(Guid id, Guid featureId, CancellationToken cancellationToken)
        => _applications.EnableFeature(id, featureId, cancellationToken);
}
