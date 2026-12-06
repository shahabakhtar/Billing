using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;


[ApiController]
[Route("api/admin/users")]
public class AdminUsersController : BaseController
{
    private readonly AdminUserService _adminUsers;

    public AdminUsersController(AdminUserService adminUsers, ControllerInjector controllerInjector) : base(controllerInjector)
    {
        _adminUsers = adminUsers;
    }

    [HttpPost("list")]
    [RequiredPermissions(Permissions.UsersRead)]
    public Task<PaginatedResponse<AdminUserDto>> List([FromBody] PaginationRequest? request)
        => _adminUsers.GetList(request);

    [HttpGet("email-taken")]
    [RequiredPermissions(Permissions.UsersCreate, Permissions.UsersRead)]
    public Task<EmailTakenDto> EmailTaken([FromQuery] string? email)
        => _adminUsers.EmailTaken(email);

    [HttpGet("{id:guid}")]
    [RequiredPermissions(Permissions.UsersRead)]
    public Task<AdminUserDto> Get(Guid id)
        => _adminUsers.Get(id);

    /// <summary>Invites a new admin user and emails them a link to set a password.</summary>
    [HttpPost]
    [RequiredPermissions(Permissions.UsersCreate)]
    public Task<AdminUserDto> Create([FromBody] CreateAdminUserRequest request, CancellationToken cancellationToken)
        => _adminUsers.Create(request, cancellationToken);

    [HttpPut("{id:guid}")]
    [RequiredPermissions(Permissions.UsersUpdate)]
    public Task<AdminUserDto> Update(Guid id, [FromBody] UpdateAdminUserRequest request, CancellationToken cancellationToken)
        => _adminUsers.Update(id, request, cancellationToken);

    [HttpPut("{id:guid}/role")]
    [RequiredPermissions(Permissions.UsersUpdate)]
    public Task<AdminUserDto> ChangeRole(Guid id, [FromBody] ChangeAdminRoleRequest request, CancellationToken cancellationToken)
        => _adminUsers.ChangeRole(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [RequiredPermissions(Permissions.UsersDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _adminUsers.Delete(id, cancellationToken);
        return Ok();
    }

    [HttpPost("{id:guid}/lock")]
    [RequiredPermissions(Permissions.UsersUpdate)]
    public Task<AdminUserDto> Lock(Guid id, CancellationToken cancellationToken)
        => _adminUsers.Lock(id, cancellationToken);

    [HttpPost("{id:guid}/unlock")]
    [RequiredPermissions(Permissions.UsersUpdate)]
    public Task<AdminUserDto> Unlock(Guid id, CancellationToken cancellationToken)
        => _adminUsers.Unlock(id, cancellationToken);

    [HttpPost("{id:guid}/invitation/resend")]
    [RequiredPermissions(Permissions.UsersCreate)]
    public Task<AdminUserDto> ResendInvitation(Guid id, CancellationToken cancellationToken)
        => _adminUsers.ResendInvitation(id, cancellationToken);

    [HttpDelete("{id:guid}/invitation")]
    [RequiredPermissions(Permissions.UsersCreate)]
    public async Task<IActionResult> CancelInvitation(Guid id, CancellationToken cancellationToken)
    {
        await _adminUsers.CancelInvitation(id, cancellationToken);
        return Ok();
    }
}
