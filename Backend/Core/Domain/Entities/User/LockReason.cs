namespace Billing.Core.Domain.Entities;

/// <summary>Why a user's <see cref="AuthStatus"/> is <see cref="AuthStatus.Locked"/>. The sign-in screens explain each one differently.</summary>
public enum LockReason
{
    /// <summary>Too many wrong passwords in a row (see <c>LoginLockout</c>).</summary>
    TooManyAttempts = 1,

    /// <summary>An admin locked the account by hand.</summary>
    LockedByAdmin = 2
}
