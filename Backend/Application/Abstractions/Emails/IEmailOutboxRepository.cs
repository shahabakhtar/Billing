using Billing.Core.Domain.Entities.Emails;

namespace Billing.Application.Abstractions;

/// <summary>Reads the email log. Emails are queued through IEmailService, never added here.</summary>
public interface IEmailOutboxRepository : IGenericRepository<EmailOutboxMessage>
{
}
