using Billing.Application.Common;
using Billing.Core.Domain.Common;
using Billing.Infrastructure.Persistence;
using Billing.Infrastructure.Security;
using Microsoft.AspNetCore.Http;

namespace Billing.Infrastructure.Injectors;

public class BaseInjector<T> where T : class, IEntity
{
    public ICurrentUser CurrentUser { get; }
    public ICurrentTenant CurrentTenant { get; }
    public AppDbContext Context { get; }
    public IHttpContextAccessor HttpContextAccessor { get; }

    public BaseInjector(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
    {
        CurrentUser = currentUser;
        CurrentTenant = httpContextAccessor.HttpContext != null
            ? httpContextAccessor.GetCurrentTenant()
            : currentTenant;
        HttpContextAccessor = httpContextAccessor;
        Context = context;
    }
}
