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
    private readonly PlanPriceService _prices;
    private readonly PlanPublishService _publishing;

    public AdminPlansController(PlanService plans, PlanPriceService prices, PlanPublishService publishing, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _plans = plans;
        _prices = prices;
        _publishing = publishing;
    }

    #region Plans
    [HttpPost("plans/list")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PaginatedResponse<PlanDto>> List([FromBody] PaginationRequest? request)
        => _plans.GetList(request);

    [HttpGet("plans/{id:guid}")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PlanDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _plans.Get(id, cancellationToken);

    [HttpPost("plans/{id:guid}/organizations/list")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PaginatedResponse<PlanOrganizationDto>> Organizations(Guid id, [FromBody] PaginationRequest? request)
        => _plans.GetOrganizations(id, request);

    [HttpPost("plans")]
    [RequiredPermissions(Permissions.PlansCreate)]
    public Task<PlanDetailsDto> Create([FromBody] SavePlanRequest request, CancellationToken cancellationToken)
        => _plans.Create(request, cancellationToken);

    [HttpDelete("plans/{id:guid}")]
    [RequiredPermissions(Permissions.PlansDelete)]
    public Task Delete(Guid id, [FromQuery] uint? rowVersion, CancellationToken cancellationToken)
        => _plans.Delete(id, rowVersion, cancellationToken);

    [HttpPut("plans/{id:guid}")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanDetailsDto> Update(Guid id, [FromBody] SavePlanRequest request, CancellationToken cancellationToken)
        => _plans.Update(id, request, cancellationToken);

    [HttpGet("plans/name-taken")]
    [RequiredPermissions(Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<PlanNameTakenDto> IsNameUsed([FromQuery] string? name, [FromQuery] Guid? exceptId, CancellationToken cancellationToken)
        => _plans.IsNameUsed(name, exceptId, cancellationToken);

    [HttpGet("plans/code-taken")]
    [RequiredPermissions(Permissions.PlansCreate, Permissions.PlansUpdate)]
    public Task<PlanCodeTakenDto> IsCodeUsed([FromQuery] string? code, [FromQuery] Guid? exceptId, CancellationToken cancellationToken)
        => _plans.IsCodeUsed(code, exceptId, cancellationToken);
    #endregion

    #region Applications step
    // Applications and features to choose from.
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
    #endregion

    #region Prices step
    // A draft saves all its prices at once; a published plan changes them one at a time.
    [HttpGet("plans/{id:guid}/prices")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PlanPricesDto> PlanPrices(Guid id, CancellationToken cancellationToken)
        => _prices.GetPlanPrices(id, cancellationToken);

    [HttpPut("plans/{id:guid}/prices")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPricesDto> SaveDraftPrices(Guid id, [FromBody] SavePlanPricesRequest request, CancellationToken cancellationToken)
        => _prices.SaveDraftPrices(id, request, cancellationToken);

    [HttpPost("plans/{id:guid}/prices")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPricesDto> AddPrice(Guid id, [FromBody] AddPlanPriceRequest request, CancellationToken cancellationToken)
        => _prices.AddPrice(id, request, cancellationToken);

    [HttpPut("plans/{id:guid}/prices/{priceId:guid}")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPricesDto> ChangePrice(Guid id, Guid priceId, [FromBody] ChangePlanPriceRequest request, CancellationToken cancellationToken)
        => _prices.ChangePrice(id, priceId, request, cancellationToken);

    [HttpGet("plans/{id:guid}/prices/{priceId:guid}/switch-off-impact")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPriceSwitchOffImpactDto> PriceSwitchOffImpact(Guid id, Guid priceId, CancellationToken cancellationToken)
        => _prices.GetSwitchOffImpact(id, priceId, cancellationToken);

    [HttpPost("plans/{id:guid}/prices/{priceId:guid}/switch-off")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPricesDto> SwitchPriceOff(Guid id, Guid priceId, [FromQuery] uint? rowVersion, CancellationToken cancellationToken)
        => _prices.SwitchPriceOff(id, priceId, rowVersion, cancellationToken);

    [HttpPost("plans/{id:guid}/prices/{priceId:guid}/switch-on")]
    [RequiredPermissions(Permissions.PlansUpdate)]
    public Task<PlanPricesDto> SwitchPriceOn(Guid id, Guid priceId, [FromQuery] uint? rowVersion, CancellationToken cancellationToken)
        => _prices.SwitchPriceOn(id, priceId, rowVersion, cancellationToken);
    #endregion

    #region Publishing
    [HttpGet("plans/{id:guid}/publish-check")]
    [RequiredPermissions(Permissions.PlansRead)]
    public Task<PlanPublishCheckDto> PublishCheck(Guid id, CancellationToken cancellationToken)
        => _publishing.GetPublishCheck(id, cancellationToken);

    [HttpPost("plans/{id:guid}/publish")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanDetailsDto> Publish(Guid id, [FromBody] PublishPlanRequest request, CancellationToken cancellationToken)
        => _publishing.Publish(id, request, cancellationToken);

    [HttpPut("plans/{id:guid}/publish-schedule")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanPublishCheckDto> SchedulePublish(Guid id, [FromBody] SchedulePlanPublishRequest request, CancellationToken cancellationToken)
        => _publishing.SchedulePublish(id, request, cancellationToken);

    [HttpDelete("plans/{id:guid}/publish-schedule")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanPublishCheckDto> CancelScheduledPublish(Guid id, [FromQuery] uint? rowVersion, CancellationToken cancellationToken)
        => _publishing.CancelScheduledPublish(id, rowVersion, cancellationToken);
    #endregion

    #region Switching the plan off and on
    [HttpGet("plans/{id:guid}/switch-off-impact")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanSwitchOffImpactDto> GetSwitchOffImpact(Guid id, CancellationToken cancellationToken)
        => _publishing.GetSwitchOffImpact(id, cancellationToken);

    [HttpPost("plans/{id:guid}/switch-off")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanSwitchOffImpactDto> SwitchOff(Guid id, [FromBody] SwitchPlanOffRequest request, CancellationToken cancellationToken)
        => _publishing.SwitchOff(id, request, cancellationToken);

    [HttpPost("plans/{id:guid}/switch-on")]
    [RequiredPermissions(Permissions.PlansPublish)]
    public Task<PlanDetailsDto> SwitchOn(Guid id, [FromBody] PublishPlanRequest request, CancellationToken cancellationToken)
        => _publishing.SwitchOn(id, request, cancellationToken);
    #endregion
}
