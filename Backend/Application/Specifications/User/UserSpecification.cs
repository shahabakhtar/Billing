using Billing.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public sealed class UserSpecification : BaseSpecification<User>
{
    public Guid? Id { get; set; }
    public IReadOnlyCollection<Guid>? Ids { get; set; }
    public string? Email { get; set; }
    public bool MatchEmailExactly { get; set; }
    public Portal? Portal { get; set; }
    public AuthStatus? AuthStatus { get; set; }

    /// <summary>Users in any of these statuses; null or empty means no status filter.</summary>
    public IReadOnlyCollection<AuthStatus>? AuthStatuses { get; set; }

    public Guid? RoleId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ServiceId { get; set; }
    public bool? IsSuper { get; set; }
    public bool? EmailConfirmed { get; set; }
    public string? SearchTerm { get; set; }

    /// <summary>Hides users whose status is Deleted.</summary>
    public bool ExcludeDeleted { get; set; }

    public static UserSpecification ForLogin(string email, Portal portal) => new()
    {
        AsNoTracking = false,
        IgnoreQueryFilters = true,
        Email = email,
        MatchEmailExactly = true,
        Portal = portal
    };

    public override void BindFilters(Dictionary<string, object>? filters)
    {
        if (filters == null)
            return;

        BindEnum<Portal>(filters, "portal", "Portal", value => Portal = value);
        BindEnum<AuthStatus>(filters, "authStatus", "AuthStatus", value => AuthStatus = value);
        BindGuid(filters, "roleId", "RoleId", value => RoleId = value);
        BindGuid(filters, "tenantId", "TenantId", value => TenantId = value);
        BindGuid(filters, "serviceId", "ServiceId", value => ServiceId = value);
        BindBool(filters, "isSuper", "IsSuper", value => IsSuper = value);
        BindBool(filters, "emailConfirmed", "EmailConfirmed", value => EmailConfirmed = value);
        if (TryTakeFilter(filters, "search", "SearchTerm", out var search))
            SearchTerm = search;
    }

    public override IQueryable<User> ApplyIncludes(IQueryable<User> query) => query.Include(user => user.Role);

    public override IQueryable<User> ApplyFilters(IQueryable<User> query)
    {
        if (Id != null)
            query = query.Where(user => user.Id == Id);
        if (Ids != null)
            query = query.Where(user => Ids.Contains(user.Id));
        if (Portal != null)
            query = query.Where(user => user.Portal == Portal);
        if (AuthStatus != null)
            query = query.Where(user => user.AuthStatus == AuthStatus);
        if (AuthStatuses is { Count: > 0 })
        {
            var statuses = AuthStatuses.ToList();
            query = query.Where(user => statuses.Contains(user.AuthStatus));
        }
        if (ExcludeDeleted)
            query = query.Where(user => user.AuthStatus != Core.Domain.Entities.AuthStatus.Deleted);
        if (RoleId != null)
            query = query.Where(user => user.RoleId == RoleId);
        if (TenantId != null)
            query = query.Where(user => user.TenantId == TenantId);
        if (ServiceId != null)
            query = query.Where(user => user.ServiceId == ServiceId);
        if (IsSuper != null)
            query = query.Where(user => user.IsSuper == IsSuper);
        if (EmailConfirmed != null)
            query = query.Where(user => user.EmailConfirmed == EmailConfirmed);
        if (MatchEmailExactly && !string.IsNullOrWhiteSpace(Email))
        {
            var normalized = Email.Trim().ToLower();
            query = query.Where(user => user.Email.ToLower() == normalized || user.UserName.ToLower() == normalized);
        }

        return query;
    }

    public override IQueryable<User> ApplySearch(IQueryable<User> query)
    {
        if (MatchEmailExactly || string.IsNullOrWhiteSpace(SearchTerm))
            return query;

        var term = SearchTerm.Trim().ToLower();
        return query.Where(user =>
            user.Email.ToLower().Contains(term)
            || user.UserName.ToLower().Contains(term)
            || user.FirstName.ToLower().Contains(term)
            || user.LastName.ToLower().Contains(term)
            || user.PhoneNumber.ToLower().Contains(term));
    }

    public override IQueryable<User> ApplySorting(IQueryable<User> query)
        => query.OrderBy(user => user.FirstName).ThenBy(user => user.LastName);
}
