using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Billing.WebApi.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting(RateLimitingService.SignInPolicy)]
public class AuthController : BaseController
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    public Task<AuthResponse> Login([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.Login(request, RequestContext(), cancellationToken);

    [HttpPost("system/login")]
    [HttpPost("admin/login")]
    public Task<AuthResponse> SystemLogin([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.SystemLogin(request, RequestContext(), cancellationToken);

    [HttpPost("client/login")]
    public Task<AuthResponse> ClientLogin([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.ClientLogin(request, RequestContext(), cancellationToken);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _authService.Logout(BearerToken(), cancellationToken);
        return Ok();
    }
}
