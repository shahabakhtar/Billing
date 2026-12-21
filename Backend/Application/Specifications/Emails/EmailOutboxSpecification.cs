using Billing.Core.Domain.Entities.Emails;

namespace Billing.Application.Specifications;

public sealed class EmailOutboxSpecification : BaseSpecification<EmailOutboxMessage>
{
    public Guid? AttachedInvoiceId { get; set; }
    public EmailOutboxStatus? Status { get; set; }
    public bool NewestFirst { get; set; }

    public override IQueryable<EmailOutboxMessage> ApplyFilters(IQueryable<EmailOutboxMessage> query)
    {
        if (AttachedInvoiceId != null)
            query = query.Where(message => message.AttachedInvoiceId == AttachedInvoiceId);
        if (Status != null)
            query = query.Where(message => message.Status == Status);
        return query;
    }

    public override IQueryable<EmailOutboxMessage> ApplySorting(IQueryable<EmailOutboxMessage> query)
        => NewestFirst ? query.OrderByDescending(message => message.CreatedAt) : query.OrderBy(message => message.CreatedAt);
}
