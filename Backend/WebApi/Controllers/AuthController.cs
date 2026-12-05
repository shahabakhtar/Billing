using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : BaseController
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    public Task<AuthResponse> Login([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.Login(request, Context(), cancellationToken);

    [HttpPost("system/login")]
    [HttpPost("admin/login")]
    public Task<AuthResponse> SystemLogin([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.SystemLogin(request, Context(), cancellationToken);

    [HttpPost("client/login")]
    public Task<AuthResponse> ClientLogin([FromBody] AuthRequest request, CancellationToken cancellationToken)
        => _authService.ClientLogin(request, Context(), cancellationToken);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _authService.Logout(BearerToken(), cancellationToken);
        return Ok();
    }

    private LoginContext Context() => new()
    {
        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
        UserAgent = Request.Headers.UserAgent.ToString()
    };

    private string BearerToken()
    {
        var header = Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim()
            : string.Empty;
    }
}
