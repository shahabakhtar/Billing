namespace Billing.Application.Emails;

/// <summary>Forgot password, for an Active admin. Template: PasswordReset.razor.</summary>
public sealed record PasswordResetEmail(string FirstName, string ResetLink, int ExpiresInMinutes) : IEmailModel;

/// <summary>Forgot password, for a Locked admin: a reset wouldn't let them in. Template: PasswordResetLocked.razor.</summary>
public sealed record PasswordResetLockedEmail(string FirstName) : IEmailModel;

/// <summary>Forgot password, for an admin who hasn't accepted their invitation. Template: PasswordResetInvited.razor.</summary>
public sealed record PasswordResetInvitedEmail(string FirstName) : IEmailModel;

/// <summary>After a password change or reset. Template: PasswordChanged.razor.</summary>
public sealed record PasswordChangedEmail(string FirstName, DateTime ChangedAtUtc, string ForgotPasswordLink) : IEmailModel;
