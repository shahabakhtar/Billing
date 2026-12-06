using Billing.Application.DTO;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin/roles")]
public class AdminRolesController : BaseController
{
    private readonly AdminUserService _adminUsers;

    public AdminRolesController(AdminUserService adminUsers, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _adminUsers = adminUsers;
    }

    [HttpGet]
    [RequiredPermissions(Permissions.UsersRead)]
    public Task<IReadOnlyList<RoleOptionDto>> List(CancellationToken cancellationToken)
        => _adminUsers.GetRoles(cancellationToken);
}
