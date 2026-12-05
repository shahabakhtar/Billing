namespace Billing.Core.Domain.Common;

public interface ILogCreated
{
    DateTime CreatedAt { get; set; }
    Guid? CreatedBy { get; set; }
}
