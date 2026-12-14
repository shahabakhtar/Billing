using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class InvoiceSpecification : BaseSpecification<BillingInvoice>
{
    public Guid? Id { get; set; }
    public Guid? TenantId { get; set; }
    public bool? IsUnpaid { get; set; }
    public bool IncludeLines { get; set; }
    public bool NewestFirst { get; set; }
    public bool OldestDueFirst { get; set; }

    public override IQueryable<BillingInvoice> ApplyIncludes(IQueryable<BillingInvoice> query)
        => IncludeLines ? query.Include(invoice => invoice.Lines.OrderBy(line => line.SortOrder)) : query;

    public override IQueryable<BillingInvoice> ApplyFilters(IQueryable<BillingInvoice> query)
    {
        if (Id != null)
            query = query.Where(invoice => invoice.Id == Id);
        if (TenantId != null)
            query = query.Where(invoice => invoice.TenantId == TenantId);
        if (IsUnpaid == true)
            query = query.Where(invoice =>
                invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.PartiallyPaid);
        return query;
    }

    public override IQueryable<BillingInvoice> ApplySorting(IQueryable<BillingInvoice> query)
    {
        if (OldestDueFirst)
            return query.OrderBy(invoice => invoice.DueOn).ThenBy(invoice => invoice.IssuedAt);
        if (NewestFirst)
            return query.OrderByDescending(invoice => invoice.IssuedAt).ThenByDescending(invoice => invoice.Number);
        return query;
    }
}
