using Billing.Application.Common;

namespace Billing.Infrastructure.Security;

public sealed class CurrentTenant : ICurrentTenant
{
    public CurrentTenant(Guid id)
    {
        Id = id;
    }

    public Guid Id { get; }
    public bool IsSet => Id != Guid.Empty;
}
