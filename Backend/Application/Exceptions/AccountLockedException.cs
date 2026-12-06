using Billing.Core.Domain.Entities;

namespace Billing.Application.Exceptions;

/// <summary>
/// Sign-in refused because the account is locked. Answered with 423 so the portal can tell it apart from a wrong
/// password (401) and show the Account locked screen; <see cref="Reason"/> says which version of that screen.
/// </summary>
public sealed class AccountLockedException : ApplicationException
{
    public const string DefaultMessage = "This account is locked. Ask an admin to unlock it.";

    public LockReason Reason { get; }

    public AccountLockedException(LockReason reason) : base(DefaultMessage)
    {
        Reason = reason;
    }
}
