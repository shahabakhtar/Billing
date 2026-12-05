using System.Security.Cryptography;

namespace Billing.Application.Helpers;

public static class PasswordHasher
{
    private const int Iterations = 210_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        var payload = new byte[1 + SaltSize + KeySize];
        payload[0] = 0x01;
        salt.CopyTo(payload.AsSpan(1));
        key.CopyTo(payload.AsSpan(1 + SaltSize));
        return Convert.ToBase64String(payload);
    }

    public static bool Verify(string? hash, string password)
    {
        if (string.IsNullOrWhiteSpace(hash) || string.IsNullOrEmpty(password))
            return false;

        byte[] payload;
        try
        {
            payload = Convert.FromBase64String(hash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (payload.Length != 1 + SaltSize + KeySize || payload[0] != 0x01)
            return false;

        var salt = payload.AsSpan(1, SaltSize);
        var stored = payload.AsSpan(1 + SaltSize, KeySize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return CryptographicOperations.FixedTimeEquals(stored, key);
    }
}
