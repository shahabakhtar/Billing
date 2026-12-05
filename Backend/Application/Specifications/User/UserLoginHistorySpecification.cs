using Billing.Core.Domain.Entities;

namespace Billing.Application.Specifications;

public sealed class UserLoginHistorySpecification : BaseSpecification<UserLoginHistory>
{
    public Guid? UserId { get; set; }
    public Guid? ServiceId { get; set; }
    public bool? IsFailedLogin { get; set; }

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindGuid(filters, "userId", "UserId", value => UserId = value);
        BindGuid(filters, "serviceId", "ServiceId", value => ServiceId = value);
        BindBool(filters, "isFailedLogin", "IsFailedLogin", value => IsFailedLogin = value);
    }

    public override IQueryable<UserLoginHistory> ApplyFilters(IQueryable<UserLoginHistory> query)
    {
        if (UserId != null)
            query = query.Where(history => history.UserId == UserId);
        if (ServiceId != null)
            query = query.Where(history => history.ServiceId == ServiceId);
        if (IsFailedLogin != null)
            query = query.Where(history => history.IsFailedLogin == IsFailedLogin);
        return query;
    }

    public override IQueryable<UserLoginHistory> ApplySorting(IQueryable<UserLoginHistory> query)
        => query.OrderByDescending(history => history.LoginTime);
}
