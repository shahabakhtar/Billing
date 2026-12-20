using System.Security.Cryptography;
using System.Text;
using Billing.Application.Config;
using Billing.Infrastructure.Products;
using Billing.WebApi.ApiHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Billing.WebApi.Filters;

/// <summary>Lets only Company Suits in, by the signature on the request. Use together with AllowAnonymous, because there is no sign-in.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SuitesSignedRequestAttribute : Attribute, IAsyncAuthorizationFilter
{
    private const int AllowedClockDifferenceSeconds = 300;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var secret = context.HttpContext.RequestServices.GetRequiredService<IOptions<SuitesConfig>>().Value.SigningSecret;
        if (string.IsNullOrWhiteSpace(secret) || !await IsSigned(context.HttpContext.Request, secret))
            context.Result = new UnauthorizedObjectResult(new ErrorObject("The request is not signed by Company Suits.", "401 Unauthorized"));
    }

    #region Private helpers

    private static async Task<bool> IsSigned(HttpRequest request, string secret)
    {
        var timestamp = request.Headers["X-Timestamp"].ToString();
        var signature = request.Headers["X-Signature"].ToString();
        if (!long.TryParse(timestamp, out var unixSeconds)
            || Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (decimal)unixSeconds) > AllowedClockDifferenceSeconds)
            return false;

        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        request.Body.Position = 0;

        var expected = SuitesClient.Sign(secret, timestamp, request.Method, SignedPath(request), body);
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    // Deployments may serve the API under a prefix, which Suits does not sign.
    private static string SignedPath(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;
        var start = path.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
        return (start > 0 ? path[start..] : path) + request.QueryString.Value;
    }

    #endregion
}
