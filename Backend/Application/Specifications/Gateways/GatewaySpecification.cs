using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Specifications;

public sealed class GatewaySpecification : BaseSpecification<BillingGateway>
{
    public Guid? Id { get; set; }
    public string? Code { get; set; }
    public bool? IsActive { get; set; }
    public string? SearchTerm { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindBool(filters, "isActive", "IsActive", value => IsActive = value);
    }

    public override IQueryable<BillingGateway> ApplyFilters(IQueryable<BillingGateway> query)
    {
        if (Id != null)
            query = query.Where(gateway => gateway.Id == Id);
        if (Code != null)
            query = query.Where(gateway => gateway.Code == Code);
        if (IsActive != null)
            query = query.Where(gateway => gateway.IsActive == IsActive);
        return query;
    }

    public override IQueryable<BillingGateway> ApplySearch(IQueryable<BillingGateway> query)
    {
        if (string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(gateway => gateway.Name.ToLower().Contains(term) || gateway.Code.ToLower().Contains(term));
    }

    public override IQueryable<BillingGateway> ApplySorting(IQueryable<BillingGateway> query)
        => query.OrderByDescending(gateway => gateway.IsCash).ThenBy(gateway => gateway.Name);
}
