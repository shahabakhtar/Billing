using System.Security.Cryptography;
using System.Text;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Common;

/// <summary>
/// Single-use codes for <see cref="UserActionToken"/>. The plain code goes only into the email link; the database keeps
/// its SHA-256, so a leaked database cannot be used to accept an invitation or reset a password.
/// </summary>
public static class ActionToken
{
    /// <summary>How long an invitation link works.</summary>
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    public static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromHours(1);

    /// <summary>Why a System-portal link can't be used, or null when it can; the user must be in one of <paramref name="allowed"/>.</summary>
    public static LinkProblem? ProblemWith(ActionTokenInfo? link, DateTime now, params AuthStatus[] allowed)
    {
        if (link == null || link.Portal != Portal.System || link.UserStatus == AuthStatus.Deleted)
            return LinkProblem.Invalid;
        if (link.UsedAt != null)
            return LinkProblem.Used;
        if (link.RevokedAt != null)
            return LinkProblem.Replaced;
        if (!allowed.Contains(link.UserStatus))
            return LinkProblem.Invalid;
        if (link.ExpiresAt <= now)
            return LinkProblem.Expired;
        return null;
    }

    /// <summary>A new random code (256 bits, URL-safe) and the hash to store for it.</summary>
    public static (string Token, string Hash) Create()
    {
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    /// <summary>Lower-case hex SHA-256 of the code.</summary>
    public static string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>A new open token for the user; returns the plain code to put in the email.</summary>
    public static string Issue(User user, UserActionTokenPurpose purpose, TimeSpan lifetime, Guid? createdBy)
    {
        var (entity, token) = New(user.Id, purpose, lifetime, createdBy);
        user.ActionTokens.Add(entity);
        return token;
    }

    /// <summary>A new open token entity and the plain code to put in the email.</summary>
    public static (UserActionToken Entity, string Token) New(Guid userId, UserActionTokenPurpose purpose, TimeSpan lifetime, Guid? createdBy)
    {
        var (token, hash) = Create();
        var now = DateTime.UtcNow;
        return (new UserActionToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = purpose,
            TokenHash = hash,
            ExpiresAt = now.Add(lifetime),
            CreatedAt = now,
            CreatedBy = createdBy
        }, token);
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
