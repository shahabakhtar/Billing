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
public class AdminRegionsController : BaseController
{
    private readonly RegionService _regions;

    public AdminRegionsController(RegionService regions, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _regions = regions;
    }

    // For region dropdowns, which the plan price forms show too.
    [HttpPost("regions/lookup")]
    [RequiredPermissions(Permissions.RegionsRead, Permissions.PlansRead, Permissions.PlansCreate, Permissions.PlansUpdate, Permissions.OrganizationsRead)]
    public Task<PaginatedResponse<RegionOptionDto>> Lookup([FromBody] PaginationRequest? request)
        => _regions.Lookup(request);

    [HttpPost("regions/list")]
    [RequiredPermissions(Permissions.RegionsRead)]
    public Task<PaginatedResponse<RegionDto>> List([FromBody] PaginationRequest? request)
        => _regions.GetList(request);

    [HttpGet("regions/{id:guid}")]
    [RequiredPermissions(Permissions.RegionsRead)]
    public Task<RegionDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _regions.Get(id, cancellationToken);

    [HttpPost("regions")]
    [RequiredPermissions(Permissions.RegionsCreate)]
    public Task<RegionDetailsDto> Create([FromBody] SaveRegionRequest request, CancellationToken cancellationToken)
        => _regions.Create(request, cancellationToken);

    [HttpPut("regions/{id:guid}")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> Update(Guid id, [FromBody] SaveRegionRequest request, CancellationToken cancellationToken)
        => _regions.Update(id, request, cancellationToken);

    [HttpPut("regions/{id:guid}/default")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> SetDefault(Guid id, CancellationToken cancellationToken)
        => _regions.SetDefault(id, cancellationToken);

    [HttpGet("regions/name-taken")]
    [RequiredPermissions(Permissions.RegionsCreate, Permissions.RegionsUpdate)]
    public Task<RegionNameTakenDto> IsNameUsed([FromQuery] string? name, [FromQuery] Guid? exceptId, CancellationToken cancellationToken)
        => _regions.IsNameUsed(name, exceptId, cancellationToken);

    [HttpPost("regions/{id:guid}/countries")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> AddCountry(Guid id, [FromBody] AddRegionCountryRequest request, CancellationToken cancellationToken)
        => _regions.AddCountry(id, request, cancellationToken);

    [HttpDelete("regions/{id:guid}/countries/{countryCode}")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> RemoveCountry(Guid id, string countryCode, CancellationToken cancellationToken)
        => _regions.RemoveCountry(id, countryCode, cancellationToken);

    [HttpPut("regions/{id:guid}/countries/{countryCode}")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> MoveCountry(Guid id, string countryCode, CancellationToken cancellationToken)
        => _regions.MoveCountry(id, countryCode, cancellationToken);

    // Every gateway at once, for the region and plan price pickers.
    [HttpGet("gateways")]
    [RequiredPermissions(Permissions.GatewaysRead, Permissions.RegionsRead, Permissions.PlansRead, Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<List<GatewayDto>> AllGateways(CancellationToken cancellationToken)
        => _regions.GetAllGateways(cancellationToken);

    [HttpPost("regions/{id:guid}/gateways")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> AttachGateway(Guid id, [FromBody] AttachRegionGatewayRequest request, CancellationToken cancellationToken)
        => _regions.AttachGateway(id, request, cancellationToken);

    [HttpDelete("regions/{id:guid}/gateways/{gatewayId:guid}")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> DetachGateway(Guid id, Guid gatewayId, CancellationToken cancellationToken)
        => _regions.DetachGateway(id, gatewayId, cancellationToken);

    [HttpPut("regions/{id:guid}/gateways/{gatewayId:guid}")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> SetGatewayEnabled(
        Guid id, Guid gatewayId, [FromBody] SetRegionGatewayEnabledRequest request, CancellationToken cancellationToken)
        => _regions.SetGatewayEnabled(id, gatewayId, request, cancellationToken);

    [HttpPut("regions/{id:guid}/gateways/order")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<RegionDetailsDto> ReorderGateways(Guid id, [FromBody] ReorderRegionGatewaysRequest request, CancellationToken cancellationToken)
        => _regions.ReorderGateways(id, request, cancellationToken);

    [HttpGet("regions/{id:guid}/gateways/{gatewayId:guid}/impact")]
    [RequiredPermissions(Permissions.RegionsUpdate)]
    public Task<GatewayImpactDto> GatewayImpact(Guid id, Guid gatewayId, CancellationToken cancellationToken)
        => _regions.GetGatewayImpact(id, gatewayId, cancellationToken);

    [HttpPost("countries/lookup")]
    [RequiredPermissions(Permissions.RegionsRead, Permissions.OrganizationsCreate)]
    public Task<PaginatedResponse<CountryOptionDto>> LookupCountries([FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _regions.LookupCountries(request, cancellationToken);
}
