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
}
