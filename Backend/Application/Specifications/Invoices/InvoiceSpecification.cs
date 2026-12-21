using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class InvoiceSpecification : BaseSpecification<BillingInvoice>
{
    public Guid? Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? TenantSubscriptionId { get; set; }
    public Guid? ReplacesInvoiceId { get; set; }
    public bool? IsUnpaid { get; set; }
    public bool IncludeLines { get; set; }
    public bool NewestFirst { get; set; }
    public bool OldestDueFirst { get; set; }

    public IReadOnlyCollection<InvoiceStatus>? Statuses { get; set; }
    public IReadOnlyCollection<InvoiceKind>? Kinds { get; set; }
    // The "gateway" filter gives gateway codes; the caller turns them into GatewayIds, which the query uses.
    public IReadOnlyCollection<string>? GatewayCodes { get; set; }
    public IReadOnlyCollection<Guid>? GatewayIds { get; set; }
    public DateOnly? IssuedFrom { get; set; }
    public DateOnly? IssuedTo { get; set; }
    public DateOnly? DueFrom { get; set; }
    public DateOnly? DueTo { get; set; }
    public decimal? AmountMin { get; set; }
    public decimal? AmountMax { get; set; }
    public string? SearchTerm { get; set; }
    // Invoices of these organizations match the search term too: the caller looks them up by name.
    public IReadOnlyCollection<Guid>? SearchTenantIds { get; set; }
    public string SortBy { get; set; } = "";
    public bool SortDescending { get; set; } = true;

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindEnumList<InvoiceStatus>(filters, "status", "Status", values => Statuses = values);
        BindEnumList<InvoiceKind>(filters, "kind", "Kind", values => Kinds = values);
        BindStringList(filters, "gateway", "Gateway", values => GatewayCodes = values);
        BindDate(filters, "issuedFrom", "IssuedFrom", value => IssuedFrom = value);
        BindDate(filters, "issuedTo", "IssuedTo", value => IssuedTo = value);
        BindDate(filters, "dueFrom", "DueFrom", value => DueFrom = value);
        BindDate(filters, "dueTo", "DueTo", value => DueTo = value);
        BindDecimal(filters, "amountMin", "AmountMin", value => AmountMin = value);
        BindDecimal(filters, "amountMax", "AmountMax", value => AmountMax = value);
    }

    public override IQueryable<BillingInvoice> ApplyIncludes(IQueryable<BillingInvoice> query)
        => IncludeLines ? query.Include(invoice => invoice.Lines.OrderBy(line => line.SortOrder)) : query;

    public override IQueryable<BillingInvoice> ApplyFilters(IQueryable<BillingInvoice> query)
    {
        if (Id != null)
            query = query.Where(invoice => invoice.Id == Id);
        if (TenantId != null)
            query = query.Where(invoice => invoice.TenantId == TenantId);
        if (TenantSubscriptionId != null)
            query = query.Where(invoice => invoice.TenantSubscriptionId == TenantSubscriptionId);
        if (ReplacesInvoiceId != null)
            query = query.Where(invoice => invoice.ReplacesInvoiceId == ReplacesInvoiceId);
        if (IsUnpaid == true)
            query = query.Where(invoice =>
                invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.PartiallyPaid);
        if (Statuses is { Count: > 0 })
            query = query.Where(invoice => Statuses.Contains(invoice.Status));
        if (Kinds is { Count: > 0 })
            query = query.Where(invoice => Kinds.Contains(invoice.Kind));
        if (GatewayIds != null)
            query = query.Where(invoice => invoice.BillingGatewayId != null && GatewayIds.Contains(invoice.BillingGatewayId.Value));
        if (IssuedFrom != null)
        {
            var from = IssuedFrom.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(invoice => invoice.IssuedAt >= from);
        }
        if (IssuedTo != null)
        {
            var before = IssuedTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(invoice => invoice.IssuedAt < before);
        }
        if (DueFrom != null)
            query = query.Where(invoice => invoice.DueOn >= DueFrom);
        if (DueTo != null)
            query = query.Where(invoice => invoice.DueOn <= DueTo);
        if (AmountMin != null)
            query = query.Where(invoice => invoice.Total >= AmountMin);
        if (AmountMax != null)
            query = query.Where(invoice => invoice.Total <= AmountMax);
        return query;
    }

    public override IQueryable<BillingInvoice> ApplySearch(IQueryable<BillingInvoice> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;
        var term = SearchTerm.Trim().ToLower();
        var tenantIds = SearchTenantIds ?? [];
        return query.Where(invoice => invoice.Number.ToLower().Contains(term) || tenantIds.Contains(invoice.TenantId));
    }

    public override IQueryable<BillingInvoice> ApplySorting(IQueryable<BillingInvoice> query)
    {
        if (OldestDueFirst)
            return query.OrderBy(invoice => invoice.DueOn).ThenBy(invoice => invoice.IssuedAt);
        if (NewestFirst)
            return query.OrderByDescending(invoice => invoice.IssuedAt).ThenByDescending(invoice => invoice.Number);
        return SortBy.ToLowerInvariant() switch
        {
            "due" => SortDescending ? query.OrderByDescending(invoice => invoice.DueOn).ThenByDescending(invoice => invoice.Number) : query.OrderBy(invoice => invoice.DueOn).ThenBy(invoice => invoice.Number),
            "amount" => SortDescending ? query.OrderByDescending(invoice => invoice.Total).ThenByDescending(invoice => invoice.Number) : query.OrderBy(invoice => invoice.Total).ThenBy(invoice => invoice.Number),
            "number" => SortDescending ? query.OrderByDescending(invoice => invoice.Number) : query.OrderBy(invoice => invoice.Number),
            _ => SortDescending ? query.OrderByDescending(invoice => invoice.IssuedAt).ThenByDescending(invoice => invoice.Number) : query.OrderBy(invoice => invoice.IssuedAt).ThenBy(invoice => invoice.Number)
        };
    }
}
