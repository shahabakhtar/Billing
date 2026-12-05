namespace Billing.Core.Domain.Common;

public interface ILogUpdated
{
    DateTime? UpdatedAt { get; set; }
    Guid? UpdatedBy { get; set; }
}
