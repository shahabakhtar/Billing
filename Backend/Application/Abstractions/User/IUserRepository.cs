using Billing.Application.DTO;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Abstractions;

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> FindForLoginAsync(string email, Portal portal, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetPermissionNamesAsync(Guid? roleId, Guid? tenantId, CancellationToken cancellationToken = default);
    Task RecordLoginAsync(User user, string token, int expiryInDays, LoginContext context, CancellationToken cancellationToken = default);
    /// <summary>Records a refused sign-in in the login history.</summary>
    Task RecordFailedLoginAsync(User user, LoginContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a wrong password and adds one to the user's failed-attempt count in a single atomic update; the
    /// attempt that reaches <paramref name="maxFailedAttempts"/> locks the account. Returns true when the account
    /// is locked afterwards, including when a concurrent attempt locked it.
    /// </summary>
    Task<bool> RecordWrongPasswordAsync(User user, LoginContext context, int maxFailedAttempts, CancellationToken cancellationToken = default);
    Task DeleteLoginTokenAsync(Guid userId, string token, CancellationToken cancellationToken = default);
    Task<LoginSession?> FindActiveSessionAsync(string token, CancellationToken cancellationToken = default);

    Task<RoleOptionDto?> FindRoleAsync(Guid roleId, Portal portal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a new user together with everything else pending in this unit of work (such as a queued email).
    /// Returns false, saving nothing, when another user already has the email in any letter case.
    /// </summary>
    Task<bool> TryAddAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>Saves pending changes; false, saving nothing, when an email would clash with another user's.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken = default);

    Task<ActionTokenInfo?> FindActionTokenAsync(string tokenHash, UserActionTokenPurpose purpose, CancellationToken cancellationToken = default);

    /// <summary>Locks an Active user and ends their sessions; false when the user was no longer Active.</summary>
    Task<bool> LockByAdminAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Gives a non-deleted user the role; false, changing nothing, when the role no longer exists.</summary>
    Task<bool> ChangeRoleAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks an Active or Locked user Deleted, ends their sessions and cancels their open codes; false when the user
    /// was in neither status.
    /// </summary>
    Task<bool> SoftDeleteAsync(Guid userId, Guid deletedBy, CancellationToken cancellationToken = default);

    /// <summary>Unlocks a Locked user and clears the failed sign-in count; false when the user was not Locked.</summary>
    Task<bool> UnlockAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Cancels the user's open tokens of the same purpose and saves the new one, with anything else pending (the email).</summary>
    Task ReplaceActionTokenAsync(UserActionToken token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Uses the reset token and sets the password of an Active or Locked user (status unchanged), cancels their other
    /// reset links, ends every session and saves anything pending (the notice). False, changing nothing, when the token
    /// is no longer open or the user is in neither status.
    /// </summary>
    Task<bool> ResetPasswordAsync(Guid tokenId, Guid userId, string passwordHash, CancellationToken cancellationToken = default);

    /// <summary>Sets an Active user's password, ends every session except <paramref name="keepSessionToken"/> and saves anything pending.</summary>
    Task<bool> ChangePasswordAsync(Guid userId, string passwordHash, string keepSessionToken, CancellationToken cancellationToken = default);

    /// <summary>Deletes a System-portal user only while Invited; false when there was none.</summary>
    Task<bool> DeleteInvitedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Returns false, changing nothing, when the token is no longer open or the user is no longer Invited.</summary>
    Task<bool> AcceptInvitationAsync(Guid tokenId, Guid userId, string passwordHash, CancellationToken cancellationToken = default);
}
