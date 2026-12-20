using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.ServiceBuilders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Billing.WebApi.Controllers;

// Public: everything under /api/auth skips sign-in; the token in the link is the proof.
[ApiController]
[Route("api/auth/invitation")]
[EnableRateLimiting(RateLimitingService.SignInPolicy)]
public class InvitationController : BaseController
{
    private readonly InvitationService _invitations;

    public InvitationController(InvitationService invitations, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _invitations = invitations;
    }

    [HttpGet]
    public Task<LinkOwnerDto> Get([FromQuery] string? token, CancellationToken cancellationToken)
        => _invitations.Get(token, cancellationToken);

    [HttpPost("accept")]
    public Task<AcceptInvitationResponse> Accept([FromBody] AcceptInvitationRequest request, CancellationToken cancellationToken)
        => _invitations.Accept(request, cancellationToken);
}
