using Billing.WebApi.ApiHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Billing.WebApi.Filters;

public sealed class ApiResponseResultFilter : IAsyncAlwaysRunResultFilter
{
    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        context.Result = Wrap(context);
        return next();
    }

    private static IActionResult Wrap(ResultExecutingContext context)
    {
        var request = context.HttpContext.Request;

        switch (context.Result)
        {
            case FileResult:
            case ChallengeResult:
            case ForbidResult:
            case SignInResult:
            case SignOutResult:
            case RedirectResult:
            case RedirectToActionResult:
            case RedirectToRouteResult:
            case RedirectToPageResult:
            case LocalRedirectResult:
                return context.Result;

            case ObjectResult { Value: ApiResponseObject }:
                return context.Result;

            case ObjectResult objectResult:
                var status = objectResult.StatusCode ?? StatusCodes.Status200OK;
                objectResult.Value = Create(objectResult.Value, request, status);
                objectResult.DeclaredType = typeof(ApiResponseObject);
                return objectResult;

            case StatusCodeResult statusResult:
                var statusCode = statusResult.StatusCode == StatusCodes.Status204NoContent
                    ? StatusCodes.Status200OK
                    : statusResult.StatusCode;
                return new ObjectResult(Create(null, request, statusCode))
                {
                    StatusCode = statusCode
                };

            case EmptyResult:
                return new OkObjectResult(new ApiResponseObject(request));

            default:
                return context.Result;
        }
    }

    private static ApiResponseObject Create(object? data, HttpRequest request, int statusCode)
    {
        var success = statusCode is >= 200 and < 300;

        if (data is ErrorObject error)
            return new ApiResponseObject(error, request);

        if (data is List<ErrorObject> errors)
            return new ApiResponseObject(errors, request);

        if (!success && data is string message)
            return new ApiResponseObject(new ErrorObject(message), request);

        if (data is null)
            return new ApiResponseObject(request, success);

        return new ApiResponseObject(data, request, success);
    }
}
