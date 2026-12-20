using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Integrations;

/// <summary>Called by Company Suits only.</summary>
[ApiController]
[Route("api/integrations/suites")]
[AllowAnonymous]
[SuitesSignedRequest]
public class SuitesIntegrationController : BaseController
{
    private readonly SuitesSubscriptionService _subscriptions;

    public SuitesIntegrationController(SuitesSubscriptionService subscriptions, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _subscriptions = subscriptions;
    }

    // "Not linked" is an answer with empty data, not a 404: a wrong address must never look like an organization without limits.
    [HttpGet("organizations/{suitesOrganizationId:guid}/subscription")]
    public async Task<IActionResult> GetSubscription(Guid suitesOrganizationId)
        => ApiResponse((await _subscriptions.GetSubscription(suitesOrganizationId.ToString()))!);
}
