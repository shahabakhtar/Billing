namespace Billing.Application.Config;

/// <summary>
/// The first system admin, created on startup only when no system user exists yet.
/// Values come from configuration (appsettings.Development.json locally, environment variables in production).
/// </summary>
public class SeedAdminConfig
{
    public const int MinimumPasswordLength = 8;

    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@'))
            errors.Add("SeedAdmin:Email must be a valid email address.");
        if (string.IsNullOrEmpty(Password) || Password.Length < MinimumPasswordLength)
            errors.Add($"SeedAdmin:Password must be at least {MinimumPasswordLength} characters.");
        return errors;
    }
}
