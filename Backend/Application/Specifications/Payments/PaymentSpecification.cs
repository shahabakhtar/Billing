using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class PaymentSpecification : BaseSpecification<BillingInvoicePayment>
{
    public Guid? TenantId { get; set; }
    public IReadOnlyCollection<Guid>? InvoiceIds { get; set; }
    public PaymentStatus? Status { get; set; }

    public override IQueryable<BillingInvoicePayment> ApplyFilters(IQueryable<BillingInvoicePayment> query)
    {
        if (TenantId != null)
            query = query.Where(payment => payment.TenantId == TenantId);
        if (InvoiceIds != null)
            query = query.Where(payment => InvoiceIds.Contains(payment.BillingInvoiceId));
        if (Status != null)
            query = query.Where(payment => payment.Status == Status);
        return query;
    }
}
