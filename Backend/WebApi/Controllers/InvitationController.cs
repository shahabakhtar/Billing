using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers;

// Public: everything under /api/auth skips sign-in; the token in the link is the proof.
[ApiController]
[Route("api/auth/invitation")]
public class InvitationController : BaseController
{
    private readonly InvitationService _invitations;

    public InvitationController(InvitationService invitations, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _invitations = invitations;
    }

    [HttpGet]
    public Task<InvitationDto> Get([FromQuery] string? token, CancellationToken cancellationToken)
        => _invitations.Get(token, cancellationToken);

    [HttpPost("accept")]
    public Task<AcceptInvitationResponse> Accept([FromBody] AcceptInvitationRequest request, CancellationToken cancellationToken)
        => _invitations.Accept(request, cancellationToken);
}
