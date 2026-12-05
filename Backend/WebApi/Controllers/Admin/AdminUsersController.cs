using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Application.Services;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace Billing.WebApi.Controllers.Admin;

/// <summary>Admin users of the billing system. The Admin namespace limits these endpoints to the System portal.</summary>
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

    [HttpGet("{id:guid}")]
    [RequiredPermissions(Permissions.UsersRead)]
    public Task<AdminUserDto> Get(Guid id)
        => _adminUsers.Get(id);
}
