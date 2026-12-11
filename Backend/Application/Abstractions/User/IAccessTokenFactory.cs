using System.Security.Claims;

namespace Billing.Application.Abstractions;

public interface IAccessTokenFactory
{
    string Create(IEnumerable<Claim> claims, DateTime expiresUtc);
    bool TryReadUserId(string token, out Guid userId);
}
