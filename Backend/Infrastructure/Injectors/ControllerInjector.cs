using Billing.Application.Common;
using Billing.Infrastructure.Security;
using Microsoft.AspNetCore.Http;

namespace Billing.Infrastructure.Injectors;

public class ControllerInjector
{
    public ICurrentUser CurrentUser { get; }
    public ICurrentTenant CurrentTenant { get; }
    public IHttpContextAccessor HttpContextAccessor { get; }

    public ControllerInjector(IHttpContextAccessor httpContextAccessor, ICurrentUser currentUser)
    {
        CurrentUser = currentUser;
        CurrentTenant = httpContextAccessor.GetCurrentTenant();
        HttpContextAccessor = httpContextAccessor;
    }
}
