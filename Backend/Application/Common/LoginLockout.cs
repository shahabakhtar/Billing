using Billing.Core.Domain.Entities;

namespace Billing.Application.Common;

/// <summary>Locks an account after too many wrong passwords in a row. It stays locked until an admin unlocks it.</summary>
public static class LoginLockout
{
    public const int MaxFailedAttempts = 5;

    /// <summary>
    /// Only active accounts count towards a lockout, and super admins (the user or their role is <c>IsSuper</c>)
    /// are never locked, so the system can't be left without anyone able to unlock accounts.
    /// </summary>
    public static bool CanLock(User user)
        => user.AuthStatus == AuthStatus.Active && !user.IsSuper && user.Role?.IsSuper != true;
}
