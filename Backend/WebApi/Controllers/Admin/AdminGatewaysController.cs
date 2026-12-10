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
public class AdminGatewaysController : BaseController
{
    private readonly GatewayService _gateways;

    public AdminGatewaysController(GatewayService gateways, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _gateways = gateways;
    }

    [HttpPost("gateways/list")]
    [RequiredPermissions(Permissions.GatewaysRead)]
    public Task<PaginatedResponse<GatewayDto>> List([FromBody] PaginationRequest? request)
        => _gateways.GetList(request);

    [HttpGet("gateways/{id:guid}")]
    [RequiredPermissions(Permissions.GatewaysRead)]
    public Task<GatewayDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _gateways.Get(id, cancellationToken);
}
