using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin")]
public class AdminCompanyProfileController : BaseController
{
    private readonly CompanyProfileService _profile;

    public AdminCompanyProfileController(CompanyProfileService profile, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _profile = profile;
    }

    [HttpGet("company-profile")]
    [RequiredPermissions(Permissions.CompanyProfileRead)]
    public Task<CompanyProfileDto> Get(CancellationToken cancellationToken)
        => _profile.Get(cancellationToken);

    [HttpPut("company-profile")]
    [RequiredPermissions(Permissions.CompanyProfileUpdate)]
    public Task<CompanyProfileDto> Save([FromBody] SaveCompanyProfileRequest request, CancellationToken cancellationToken)
        => _profile.Save(request, cancellationToken);
}
