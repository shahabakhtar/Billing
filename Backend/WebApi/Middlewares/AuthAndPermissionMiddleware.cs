using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Entities;
using Billing.WebApi.ApiHelpers;
using Billing.WebApi.Attributes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using System.Reflection;
using System.Security.Claims;

namespace Billing.WebApi.Middlewares;

public class AuthAndPermissionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly List<string> _publicRoutes =
    [
        "/health",
        "/openapi",
        "/scalar",
        "/api/auth"
    ];

    public AuthAndPermissionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser, IUserRepository users)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (_publicRoutes.Any(route => path.StartsWith(route, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context);
            return;
        }

        var endpoint = context.GetEndpoint();
        if (endpoint == null)
        {
            await WriteError(context, "The requested API endpoint does not exist.", StatusCodes.Status404NotFound, "404 Not Found");
            return;
        }

        if (endpoint.Metadata.OfType<AllowAnonymousAttribute>().Any())
        {
            await _next(context);
            return;
        }

        var bearerToken = ExtractBearerToken(context);
        if (string.IsNullOrWhiteSpace(bearerToken))
        {
            await WriteError(context, "Unauthorized User.", StatusCodes.Status401Unauthorized, "401 Unauthorized");
            return;
        }

        var authResult = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!authResult.Succeeded || authResult.Principal == null)
        {
            await WriteError(context, "Unauthorized User.", StatusCodes.Status401Unauthorized, "401 Unauthorized");
            return;
        }

        context.User = authResult.Principal;
        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("nameid")
            ?? context.User.FindFirstValue("sub");
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            await WriteError(context, "Unauthorized User.", StatusCodes.Status401Unauthorized, "401 Unauthorized");
            return;
        }

        var session = await users.FindActiveSessionAsync(bearerToken, context.RequestAborted);
        if (session == null || session.UserId != userId || session.AuthStatus != AuthStatus.Active)
        {
            await WriteError(context, "Unauthorized User.", StatusCodes.Status401Unauthorized, "401 Unauthorized");
            return;
        }

        currentUser.Populate(session.UserId, session.TenantId, session.Permissions, session.Portal, session.ServiceId);
        var portal = session.Portal;
        var serviceId = session.ServiceId;

        var requiredPortal = ResolveRequiredPortal(endpoint);
        if (requiredPortal != null && portal != requiredPortal)
        {
            await WriteForbidden(context);
            return;
        }

        if (requiredPortal is Portal.ServicePortal or Portal.ServiceClient && !ServiceMatchesRoute(context, serviceId))
        {
            await WriteForbidden(context);
            return;
        }

        var required = ResolveRequiredPermissions(endpoint);
        if (required.Permissions.Count == 0)
        {
            await _next(context);
            return;
        }

        var allowed = required.RequireAll
            ? required.Permissions.All(currentUser.HasPermission)
            : required.Permissions.Any(currentUser.HasPermission);
        if (!allowed)
        {
            await WriteForbidden(context);
            return;
        }

        await _next(context);
    }

    private static (IReadOnlyList<string> Permissions, bool RequireAll) ResolveRequiredPermissions(Endpoint endpoint)
    {
        var requiredAttributes = endpoint.Metadata.OfType<RequiredPermissionsAttribute>().ToList();
        var overrideAttributes = endpoint.Metadata.OfType<OverrideRequiredPermissionsAttribute>().ToList();
        if (overrideAttributes.Count > 0)
            return (overrideAttributes.SelectMany(attribute => attribute.RequiredPermissions).ToList(), false);

        return (
            requiredAttributes.SelectMany(attribute => attribute.RequiredPermissions).ToList(),
            requiredAttributes.FirstOrDefault()?.RequireAll ?? false);
    }

    private static Portal? ResolveRequiredPortal(Endpoint endpoint)
    {
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
        var methodPortal = action?.MethodInfo.GetCustomAttribute<RequirePortalAttribute>(true);
        if (methodPortal != null)
            return methodPortal.Portal;

        var controllerPortal = action?.ControllerTypeInfo.GetCustomAttribute<RequirePortalAttribute>(true);
        if (controllerPortal != null)
            return controllerPortal.Portal;

        var ns = action?.ControllerTypeInfo.Namespace ?? string.Empty;
        if (ns.Contains(".Controllers.Admin", StringComparison.Ordinal))
            return Portal.System;
        if (ns.Contains(".Controllers.Portal", StringComparison.Ordinal))
            return Portal.ServicePortal;
        if (ns.Contains(".Controllers.Client", StringComparison.Ordinal))
            return Portal.ServiceClient;

        return null;
    }

    private static bool ServiceMatchesRoute(HttpContext context, Guid? serviceId)
    {
        if (serviceId == null || serviceId == Guid.Empty)
            return false;

        var routeService = context.Request.RouteValues["serviceId"]?.ToString()
            ?? context.Request.RouteValues["applicationId"]?.ToString();
        if (string.IsNullOrWhiteSpace(routeService))
            return true;

        return Guid.TryParse(routeService, out var routeId) && routeId == serviceId;
    }

    private static string ExtractBearerToken(HttpContext context)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return authHeader["Bearer ".Length..].Trim();

        var accessToken = context.Request.Query["access_token"].ToString();
        return string.IsNullOrWhiteSpace(accessToken) ? string.Empty : accessToken;
    }

    /// <summary>The same 403 body the exception handler writes for <see cref="ForbiddenException"/>.</summary>
    private static async Task WriteForbidden(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new ApiResponseObject(
            new ErrorObject(ForbiddenException.DefaultMessage, "Permission denied", "ForbiddenException", false),
            context.Request));
    }

    private static async Task WriteError(HttpContext context, string message, int statusCode, string title)
    {
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ApiResponseObject(new ErrorObject(message, title), context.Request));
    }
}
