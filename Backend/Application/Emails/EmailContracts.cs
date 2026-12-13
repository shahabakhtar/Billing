namespace Billing.Application.Emails;

/// <summary>
/// The data for one kind of email, such as <see cref="AdminInvitationEmail"/>. Each model has exactly one Razor
/// template in Infrastructure (Emails/Templates), which holds the subject and the design. Models carry plain values;
/// the template escapes them.
/// </summary>
public interface IEmailModel;

/// <summary>Sends templated emails. Services describe what to say with a model; they never build HTML.</summary>
public interface IEmailService
{
    /// <summary>
    /// Renders the model's template and queues the email. Like <see cref="IEmailOutbox.Queue"/>, nothing is saved
    /// until the caller's next SaveChanges, so the email is stored in the same transaction as the business change.
    /// </summary>
    /// <param name="attachedInvoiceId">An invoice whose PDF is attached; it is built when the email is sent.</param>
    Task QueueAsync<TModel>(string toEmail, string toName, TModel model, Guid? attachedInvoiceId = null) where TModel : class, IEmailModel;
}

/// <summary>An email ready to send: a rendered template.</summary>
public sealed record EmailMessage(string ToEmail, string ToName, string Subject, string HtmlBody)
{
    public Guid? AttachedInvoiceId { get; init; }
    public IReadOnlyList<EmailAttachment> Attachments { get; init; } = [];
}

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>
/// Queues emails. Queuing does not send and does not save: the email is written by the caller's next
/// SaveChanges, in the same transaction as the business change, and the background worker sends it afterwards.
/// </summary>
public interface IEmailOutbox
{
    void Queue(EmailMessage message);

    /// <summary>Whether any email to this address (any letter case) was queued at or after <paramref name="since"/>.</summary>
    Task<bool> HasQueuedSinceAsync(string toEmail, DateTime since, CancellationToken cancellationToken = default);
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
