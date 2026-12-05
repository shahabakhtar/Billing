using Billing.Application.Common;
using Billing.Infrastructure.Injectors;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers;

[ApiController]
[Route("api/me")]
public class MeController : BaseController
{
    private readonly ICurrentUser _currentUser;

    public MeController(ControllerInjector controllerInjector, ICurrentUser currentUser) : base(controllerInjector)
    {
        _currentUser = currentUser;
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            Id = CurrentUserId,
            TenantId,
            ServiceId,
            Portal,
            Permissions = _currentUser.Permissions
        });
    }
}
