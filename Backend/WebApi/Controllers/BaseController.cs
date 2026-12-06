using Billing.Application.DTO;
using Billing.Core.Domain.Entities;
using Billing.Infrastructure.Injectors;
using Billing.WebApi.ApiHelpers;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace Billing.WebApi.Controllers;

[ApiController]
public abstract class BaseController : ControllerBase
{
    private readonly ControllerInjector _controllerInjector;
    protected readonly IHttpContextAccessor _httpContextAccessor;

    protected Guid? CurrentUserId => _controllerInjector.CurrentUser.UserId;
    protected Guid? TenantId => _controllerInjector.CurrentUser.TenantId;
    protected Guid? ServiceId => _controllerInjector.CurrentUser.ServiceId;
    protected Portal? Portal => _controllerInjector.CurrentUser.Portal;
    protected bool HasPermission(string permission) => _controllerInjector.CurrentUser.HasPermission(permission);

    protected BaseController()
    {
    }

    protected BaseController(ControllerInjector controllerInjector)
    {
        _controllerInjector = controllerInjector;
        _httpContextAccessor = controllerInjector.HttpContextAccessor;
    }

    protected LoginContext RequestContext() => new()
    {
        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
        UserAgent = Request.Headers.UserAgent.ToString()
    };

    protected string BearerToken()
    {
        var header = Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim()
            : string.Empty;
    }

    protected ActionResult ApiResponse()
    {
        return Ok(new ApiResponseObject(Request));
    }

    protected ActionResult ApiResponse(object data)
    {
        return Ok(new ApiResponseObject(data, Request));
    }

    protected ActionResult JsonResponse(object data)
    {
        var response = new ApiResponseObject(Request);
        try
        {
            response.Data = JsonConvert.SerializeObject(data);
            response.ResponseClass = "JsonResponse";
            response.Serialized = true;
            response.Success = true;
        }
        catch (JsonSerializationException e)
        {
            response.Data = (data is IEnumerable<object> && !(data is string)) ? Array.Empty<object>() : null;
            response.Errors?.Add(new ErrorObject(e.Message, "JSON serialization error"));
            response.Success = false;
        }
        return Ok(response);
    }

    protected ActionResult JsonResponse<T>(object data)
    {
        var response = new ApiResponseObject(Request);
        try
        {
            var serializedData = JsonConvert.SerializeObject(data);
            response.Data = JsonConvert.DeserializeObject<T>(serializedData);
            response.Success = true;
        }
        catch (JsonSerializationException e)
        {
            response.Data = (data is IEnumerable<object> && !(data is string)) ? Array.Empty<object>() : null;
            response.Errors?.Add(new ErrorObject(e.Message, "JSON serialization error"));
            response.Success = false;
        }
        return Ok(response);
    }

    protected ActionResult BadRequestApiResponse(string error)
    {
        return BadRequest(new ApiResponseObject(new ErrorObject(error), Request));
    }
}
