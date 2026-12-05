namespace Billing.Application.Common;

public interface ICurrentTenant
{
    Guid Id { get; }
    bool IsSet { get; }
}
