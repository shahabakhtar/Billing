namespace Billing.Application.Common;

// NIST guidance: a length range and a check against obvious choices, no forced mix of character types.
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "password1", "password12", "password123", "password1234", "passw0rd", "p@ssword", "p@ssw0rd",
        "12345678", "123456789", "1234567890", "0123456789", "87654321", "11111111", "00000000", "12341234",
        "qwertyui", "qwerty12", "qwerty123", "qwertyuiop", "1q2w3e4r", "1qaz2wsx", "zaq12wsx", "asdfghjk",
        "abcd1234", "abc12345", "abcdefgh", "iloveyou", "sunshine", "princess", "football", "baseball",
        "welcome1", "welcome123", "letmein1", "trustno1", "superman", "starwars", "whatever", "computer",
        "admin123", "administrator", "changeme", "default1", "billing1", "billing123"
    };

    /// <summary>Why the password cannot be used, or null when it is fine.</summary>
    public static string? Problem(string? password, string email)
    {
        password ??= string.Empty;
        if (password.Length < MinLength)
            return $"Use at least {MinLength} characters.";
        if (password.Length > MaxLength)
            return $"Use at most {MaxLength} characters.";
        if (string.IsNullOrWhiteSpace(password))
            return "Use letters, numbers or symbols, not only spaces.";

        var name = email.Split('@')[0];
        if (password.Equals(email, StringComparison.OrdinalIgnoreCase)
            || (name.Length >= 4 && password.Contains(name, StringComparison.OrdinalIgnoreCase)))
            return "Don't use your email in your password.";
        if (Common.Contains(password))
            return "This password is too common. Choose one that's harder to guess.";

        return null;
    }
}
