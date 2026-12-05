namespace Billing.Core.Domain.Common;

public interface ITenant : IEntity
{
    Guid TenantId { get; set; }
}
