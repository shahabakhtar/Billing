using Billing.Application.Common;
using Billing.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Billing.Infrastructure.Security;

public static class HttpContextTenantExtensions
{
    public static ICurrentTenant GetCurrentTenant(this IHttpContextAccessor accessor)
    {
        var http = accessor.HttpContext;
        return http == null ? new CurrentTenant(Guid.Empty) : http.GetCurrentTenant();
    }

    public static ICurrentTenant GetCurrentTenant(this HttpContext http)
    {
        var value = http.User.FindFirstValue(CustomClaimTypes.TenantId)
            ?? http.User.FindFirstValue("tid");
        return Guid.TryParse(value, out var id) && id != Guid.Empty
            ? new CurrentTenant(id)
            : new CurrentTenant(Guid.Empty);
    }

    public static Guid? GetCurrentUserId(this IHttpContextAccessor accessor)
    {
        var value = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? accessor.HttpContext?.User.FindFirstValue("nameid")
            ?? accessor.HttpContext?.User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
