using System.Diagnostics;

namespace Billing.WebApi.Helpers;

public static class TraceIdHelper
{
    public static string GetTraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;
}
