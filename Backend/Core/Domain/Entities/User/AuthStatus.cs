namespace Billing.Core.Domain.Entities;

public enum AuthStatus
{
    None = 0,
    Invited = 1,
    Active = 2,
    Locked = 3,
    Archived = 4,
    Deleted = 5
}
