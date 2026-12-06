using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin")]
public class AdminRolesController : BaseController
{
    private readonly RoleService _roles;

    public AdminRolesController(RoleService roles, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _roles = roles;
    }

    // For role dropdowns, which the user forms show too, so user permissions are enough.
    [HttpPost("roles/lookup")]
    [RequiredPermissions(Permissions.RolesRead, Permissions.UsersRead, Permissions.UsersCreate, Permissions.UsersUpdate)]
    public Task<PaginatedResponse<RoleOptionDto>> Lookup([FromBody] PaginationRequest? request)
        => _roles.Lookup(request);

    [HttpPost("roles/list")]
    [RequiredPermissions(Permissions.RolesRead)]
    public Task<PaginatedResponse<RoleDto>> List([FromBody] PaginationRequest? request, CancellationToken cancellationToken)
        => _roles.GetList(request, cancellationToken);

    [HttpGet("roles/{id:guid}")]
    [RequiredPermissions(Permissions.RolesRead)]
    public Task<RoleDetailsDto> Get(Guid id, CancellationToken cancellationToken)
        => _roles.Get(id, cancellationToken);

    [HttpGet("permissions")]
    [RequiredPermissions(Permissions.RolesRead)]
    public List<PermissionGroupDto> GetPermissions()
        => RoleService.GetPermissions();

    [HttpPost("roles")]
    [RequiredPermissions(Permissions.RolesCreate)]
    public Task<RoleDetailsDto> Create([FromBody] SaveRoleRequest request, CancellationToken cancellationToken)
        => _roles.Create(request, cancellationToken);

    [HttpPut("roles/{id:guid}")]
    [RequiredPermissions(Permissions.RolesUpdate)]
    public Task<RoleDetailsDto> Update(Guid id, [FromBody] SaveRoleRequest request, CancellationToken cancellationToken)
        => _roles.Update(id, request, cancellationToken);

    [HttpDelete("roles/{id:guid}")]
    [RequiredPermissions(Permissions.RolesDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _roles.Delete(id, cancellationToken);
        return Ok();
    }
}
