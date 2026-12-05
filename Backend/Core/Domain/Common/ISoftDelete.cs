namespace Billing.Core.Domain.Common;

public interface ISoftDelete
{
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}
