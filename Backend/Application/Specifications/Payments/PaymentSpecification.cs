using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class PaymentSpecification : BaseSpecification<BillingInvoicePayment>
{
    public Guid? TenantId { get; set; }
    public IReadOnlyCollection<Guid>? InvoiceIds { get; set; }
    public PaymentStatus? Status { get; set; }
    public Guid? BillingGatewayId { get; set; }
    public string? ExternalPaymentId { get; set; }
    public bool IncludeAttachment { get; set; }

    public override IQueryable<BillingInvoicePayment> ApplyIncludes(IQueryable<BillingInvoicePayment> query)
        => IncludeAttachment ? query.Include(payment => payment.Attachment) : query;

    public override IQueryable<BillingInvoicePayment> ApplyFilters(IQueryable<BillingInvoicePayment> query)
    {
        if (TenantId != null)
            query = query.Where(payment => payment.TenantId == TenantId);
        if (InvoiceIds != null)
            query = query.Where(payment => InvoiceIds.Contains(payment.BillingInvoiceId));
        if (Status != null)
            query = query.Where(payment => payment.Status == Status);
        if (BillingGatewayId != null)
            query = query.Where(payment => payment.BillingGatewayId == BillingGatewayId);
        if (ExternalPaymentId != null)
            query = query.Where(payment => payment.ExternalPaymentId == ExternalPaymentId);
        return query;
    }
}
