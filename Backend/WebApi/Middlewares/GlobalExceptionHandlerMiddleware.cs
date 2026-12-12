using System.Security.Claims;
using Billing.Application.Exceptions;
using Billing.WebApi.ApiHelpers;
using Billing.WebApi.Helpers;
using Serilog;

namespace Billing.WebApi.Middlewares;

public class GlobalExceptionHandlerMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        return exception switch
        {
            AccountLockedException lockedEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status423Locked,
                new ErrorObject(lockedEx.Message, "Account locked", "AccountLocked", false, lockedEx.Reason.ToString())),

            AuthException authException => WriteDomainErrorAsync(
                context,
                StatusCodes.Status401Unauthorized,
                new ErrorObject(authException.Message, authException.Title, "AuthException", false)),

            ModelValidationException validationEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                validationEx.Errors
                    .Select((error, index) => new ErrorObject(error, "Validation Failed", "ModelValidationException", false,
                        validationEx.Keys.ElementAtOrDefault(index)))
                    .ToList()),

            NotFoundException notFoundEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status404NotFound,
                new ErrorObject(notFoundEx.Message, "Not Found", "NotFoundException", notFoundEx.ShowToast, notFoundEx.Key)),

            UnauthorizedException unauthorizedEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status401Unauthorized,
                new ErrorObject(unauthorizedEx.Message, "Unauthorized", "UnauthorizedException", false)),

            LinkException linkEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                new ErrorObject(linkEx.Message, "Link", linkEx.Type, false, linkEx.Problem.ToString())),

            ForbiddenException forbiddenEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status403Forbidden,
                new ErrorObject(forbiddenEx.Message, "Permission denied", "ForbiddenException", false)),

            ApplyChangeFailedException applyChangeEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                new ErrorObject(applyChangeEx.Message, applyChangeEx.Title ?? "Action Failed", "ApplyChangeFailedException", false)),

            UserVisibleException userVisibleEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                new ErrorObject(userVisibleEx.Message, "Request Failed", "UserVisibleException", userVisibleEx.ShowToast && userVisibleEx.Key is null, key: userVisibleEx.Key)),

            System.ComponentModel.DataAnnotations.ValidationException dataAnnotationEx => WriteDomainErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                new ErrorObject(dataAnnotationEx.Message, "Validation Failed", "ValidationException", false)),

            _ => WriteUnhandledErrorAsync(context, exception)
        };
    }

    private static Task WriteUnhandledErrorAsync(HttpContext context, Exception exception)
    {
        var traceId = TraceIdHelper.GetTraceId(context);
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? string.Empty;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        Log.Error(exception,
            "Unhandled exception. TraceId: {TraceId}, Method: {Method}, Path: {Path}, UserId: {UserId}",
            traceId,
            method,
            path,
            userId ?? "anonymous");

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;

        return context.Response.WriteAsJsonAsync(new
        {
            success = false,
            message = "An unexpected error occurred.",
            traceId
        });
    }

    private static Task WriteDomainErrorAsync(HttpContext context, int statusCode, ErrorObject error)
        => WriteDomainErrorAsync(context, statusCode, [error]);

    private static Task WriteDomainErrorAsync(HttpContext context, int statusCode, List<ErrorObject> errors)
    {
        context.Response.StatusCode = statusCode;
        var response = new ApiResponseObject(errors, context.Request);
        return context.Response.WriteAsJsonAsync(response);
    }
}
