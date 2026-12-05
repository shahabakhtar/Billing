using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Billing.Application.Abstractions;
using Billing.Application.Config;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Billing.Infrastructure.Security;

public sealed class AccessTokenFactory : IAccessTokenFactory
{
    private readonly JwtConfig _jwt;

    public AccessTokenFactory(IOptions<JwtConfig> jwt)
    {
        _jwt = jwt.Value;
    }

    public string Create(IEnumerable<Claim> claims, DateTime expiresUtc)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Expires = expiresUtc,
            SigningCredentials = new SigningCredentials(SigningKey(), SecurityAlgorithms.HmacSha256Signature)
        };
        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    public bool TryReadUserId(string token, out Guid userId)
    {
        userId = Guid.Empty;
        var handler = new JwtSecurityTokenHandler();
        try
        {
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = SigningKey(),
                ValidateIssuer = true,
                ValidIssuer = _jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwt.Audience,
                NameClaimType = ClaimTypes.NameIdentifier
            }, out _);
            var value = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("nameid")
                ?? principal.FindFirstValue("sub");
            return Guid.TryParse(value, out userId);
        }
        catch (Exception exception) when (exception is SecurityTokenException or ArgumentException)
        {
            return false;
        }
    }

    private SymmetricSecurityKey SigningKey() => new(Encoding.ASCII.GetBytes(_jwt.Key));
}
