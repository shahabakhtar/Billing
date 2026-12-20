using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Billing.WebApi.Controllers;

// Public: everything under /api/auth skips sign-in; the token in the link is the proof.
[ApiController]
[Route("api/auth/password")]
[EnableRateLimiting(RateLimitingService.SignInPolicy)]
public class PasswordController : BaseController
{
    private readonly PasswordService _passwords;

    public PasswordController(PasswordService passwords, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _passwords = passwords;
    }

    [HttpPost("forgot")]
    public async Task<IActionResult> Forgot([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await _passwords.Forgot(request, cancellationToken);
        return Ok();
    }

    [HttpGet("reset")]
    public Task<LinkOwnerDto> GetReset([FromQuery] string? token, CancellationToken cancellationToken)
        => _passwords.GetReset(token, cancellationToken);

    [HttpPost("reset")]
    public Task<ResetPasswordResponse> Reset([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
        => _passwords.Reset(request, cancellationToken);
}
