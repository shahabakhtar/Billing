using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

// The signed-in admin's own account; needs no permission beyond being signed in.
[ApiController]
[Route("api/admin/account")]
public class AdminAccountController : BaseController
{
    private readonly PasswordService _passwords;

    public AdminAccountController(PasswordService passwords, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _passwords = passwords;
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await _passwords.ChangeOwn(request, BearerToken(), RequestContext(), cancellationToken);
        return Ok();
    }
}
