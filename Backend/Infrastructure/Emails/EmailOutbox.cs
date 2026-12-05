using Billing.Application.Emails;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Persistence;

namespace Billing.Infrastructure.Emails;

/// <summary>
/// Adds the email to the request's DbContext without saving. The caller's SaveChanges writes it together with
/// the business change, so either both are stored or neither is.
/// </summary>
public sealed class EmailOutbox : IEmailOutbox
{
    private readonly AppDbContext _context;

    public EmailOutbox(AppDbContext context)
    {
        _context = context;
    }

    public void Queue(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (string.IsNullOrWhiteSpace(message.ToEmail))
            throw new ArgumentException("An email needs a recipient.", nameof(message));

        var now = DateTime.UtcNow;
        _context.EmailOutboxMessages.Add(new EmailOutboxMessage
        {
            Id = Guid.NewGuid(),
            ToEmail = message.ToEmail.Trim(),
            ToName = message.ToName ?? string.Empty,
            Subject = message.Subject,
            HtmlBody = message.HtmlBody,
            Status = EmailOutboxStatus.Pending,
            Attempts = 0,
            NextAttemptAt = now,
            CreatedAt = now
        });
    }
}
