using Billing.Application.DTO;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Abstractions;

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> FindForLoginAsync(string email, Portal portal, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetPermissionNamesAsync(Guid? roleId, Guid? tenantId, CancellationToken cancellationToken = default);
    Task RecordLoginAsync(User user, string token, int expiryInDays, LoginContext context, CancellationToken cancellationToken = default);
    Task RecordFailedLoginAsync(User user, LoginContext context, CancellationToken cancellationToken = default);
    Task DeleteLoginTokenAsync(Guid userId, string token, CancellationToken cancellationToken = default);
    Task<LoginSession?> FindActiveSessionAsync(string token, CancellationToken cancellationToken = default);
}
