using Billing.Core.Domain.Entities;

namespace Billing.Application.Specifications;

public sealed class UserLoginTokenSpecification : BaseSpecification<UserLoginToken>
{
    public Guid? UserId { get; set; }
    public Guid? ServiceId { get; set; }
    public InterfaceType? Interface { get; set; }
    public string? Token { get; set; }
    public bool ActiveOnly { get; set; }

    public static UserLoginTokenSpecification ByToken(string token, Guid? userId = null) => new()
    {
        AsNoTracking = false,
        IgnoreQueryFilters = true,
        Token = token,
        UserId = userId
    };

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindGuid(filters, "userId", "UserId", value => UserId = value);
        BindGuid(filters, "serviceId", "ServiceId", value => ServiceId = value);
        BindEnum<InterfaceType>(filters, "interface", "Interface", value => Interface = value);
        BindBool(filters, "activeOnly", "ActiveOnly", value => ActiveOnly = value);
    }

    public override IQueryable<UserLoginToken> ApplyFilters(IQueryable<UserLoginToken> query)
    {
        if (UserId != null)
            query = query.Where(token => token.UserId == UserId);
        if (ServiceId != null)
            query = query.Where(token => token.ServiceId == ServiceId);
        if (Interface != null)
            query = query.Where(token => token.Interface == Interface);
        if (!string.IsNullOrWhiteSpace(Token))
            query = query.Where(token => token.LoginAccessToken == Token);
        if (ActiveOnly)
        {
            var now = DateTime.UtcNow;
            query = query.Where(token => token.ExpiresAt > now);
        }

        return query;
    }

    public override IQueryable<UserLoginToken> ApplySorting(IQueryable<UserLoginToken> query)
        => query.OrderByDescending(token => token.CreatedAt);
}
