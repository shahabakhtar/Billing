namespace Billing.Application.Config;

/// <summary>
/// SMTP server used to send every email. Bound from the "EmailConfiguration" section.
/// The account password never goes in a committed file: use user-secrets locally and environment variables on servers.
/// </summary>
public class EmailConfiguration
{
    public string SMTPServer { get; set; } = string.Empty;
    public int SMTPPort { get; set; } = 587;

    /// <summary>SMTP account (user name). Leave empty for servers without authentication, such as Mailpit.</summary>
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Port 465 uses SSL on connect; any other port uses STARTTLS.</summary>
    public bool EnableSSL { get; set; } = true;

    /// <summary>Sender shown to the recipient. Defaults to the SMTP account. Gmail rewrites it to the account anyway.</summary>
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "Billing";

    public string SenderAddress => string.IsNullOrWhiteSpace(FromEmail) ? Email : FromEmail;

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(SMTPServer))
            errors.Add("EmailConfiguration:SMTPServer is required.");
        if (SMTPPort is <= 0 or > 65535)
            errors.Add("EmailConfiguration:SMTPPort must be between 1 and 65535.");
        if (string.IsNullOrWhiteSpace(SenderAddress) || !SenderAddress.Contains('@'))
            errors.Add("EmailConfiguration:FromEmail (or Email) must be an email address.");
        if (!string.IsNullOrWhiteSpace(Email) && string.IsNullOrEmpty(Password))
            errors.Add("EmailConfiguration:Password is required when Email (the SMTP account) is set.");
        return errors;
    }
}
