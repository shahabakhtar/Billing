namespace Billing.Application.Emails;

/// <summary>An email ready to send. Build HtmlBody with <see cref="EmailLayout"/>.</summary>
public sealed record EmailMessage(string ToEmail, string ToName, string Subject, string HtmlBody);

/// <summary>
/// Queues emails. Queuing does not send and does not save: the email is written by the caller's next
/// SaveChanges, in the same transaction as the business change, and the background worker sends it afterwards.
/// </summary>
public interface IEmailOutbox
{
    void Queue(EmailMessage message);
}

/// <summary>Delivers one email to the SMTP server. Reports failure instead of throwing, so the caller can retry.</summary>
public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailSendResult(bool Success, string? Error)
{
    public static EmailSendResult Sent() => new(true, null);
    public static EmailSendResult Failed(string error) => new(false, error);
}
