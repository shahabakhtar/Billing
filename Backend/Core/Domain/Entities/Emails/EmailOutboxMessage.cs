using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Emails;

public enum EmailOutboxStatus
{
    /// <summary>Waiting to be sent, or waiting for its next retry (see NextAttemptAt).</summary>
    Pending = 0,
    Sent = 1,
    /// <summary>Gave up after the maximum number of attempts. LastError holds the reason.</summary>
    Failed = 2
}

/// <summary>
/// One email to send. Rows are saved in the same transaction as the change that caused them
/// (for example a new user and that user's invitation), then a background worker delivers them.
/// The table doubles as the email log: rows are never deleted.
/// </summary>
public class EmailOutboxMessage : IEntity
{
    public Guid Id { get; set; }

    public string ToEmail { get; set; } = string.Empty;
    public string ToName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;

    public EmailOutboxStatus Status { get; set; } = EmailOutboxStatus.Pending;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }

    // The invoice whose PDF is attached; the PDF is built when the email is sent, never stored.
    public Guid? AttachedInvoiceId { get; set; }
}
