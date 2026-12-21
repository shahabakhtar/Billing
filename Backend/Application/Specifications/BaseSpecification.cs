using Billing.Application.Specifications.Interface;
using Billing.Core.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Billing.Application.Specifications;

public abstract class BaseSpecification<T> : ISpecification<T> where T : class, IEntity
{
    public bool AsNoTracking { get; set; } = true;
    public bool IgnoreQueryFilters { get; set; }
    public bool IncludeSoftDeleted { get; set; }

    public virtual IQueryable<T> BuildQuery(IQueryable<T> query)
    {
        query = ApplyBaseFilters(query);
        query = ApplyIncludes(query);
        query = ApplyFilters(query);
        query = ApplySearch(query);
        query = ApplySorting(query);
        query = ApplyPaging(query);
        return query;
    }

    public virtual IQueryable<T> ApplyBaseFilters(IQueryable<T> query)
    {
        if (IgnoreQueryFilters)
            query = query.IgnoreQueryFilters();
        if (AsNoTracking)
            query = query.AsNoTracking();
        return query;
    }

    public virtual IQueryable<T> ApplyIncludes(IQueryable<T> query) => query;

    public virtual IQueryable<T> ApplyFilters(IQueryable<T> query) => query;

    public virtual IQueryable<T> ApplySearch(IQueryable<T> query) => query;

    public virtual IQueryable<T> ApplySorting(IQueryable<T> query) => query;

    public virtual IQueryable<T> ApplyPaging(IQueryable<T> query) => query;

    public virtual void BindFilters(Dictionary<string, object>? filters)
    {
    }

    protected static bool TryTakeRaw(Dictionary<string, object> filters, string key, string altKey, out object? raw)
        => FilterValueUtil.TryTakeRaw(filters, key, altKey, out raw);

    protected static bool TryTakeFilter(Dictionary<string, object> filters, string key, string altKey, out string? value)
    {
        if (FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
        {
            value = FilterValueUtil.ToStringValue(raw);
            return true;
        }

        value = null;
        return false;
    }

    protected static void BindGuid(Dictionary<string, object> filters, string key, string altKey, Action<Guid> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        if (FilterValueUtil.TryParseGuid(raw, out var id) && id != Guid.Empty)
            apply(id);
    }

    protected static void BindBool(Dictionary<string, object> filters, string key, string altKey, Action<bool> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        if (FilterValueUtil.TryParseBool(raw, out var parsed))
            apply(parsed);
    }

    protected static void BindEnum<TEnum>(Dictionary<string, object> filters, string key, string altKey, Action<TEnum> apply)
        where TEnum : struct, Enum
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        if (FilterValueUtil.TryParseEnum(raw, out TEnum parsed))
            apply(parsed);
    }

    protected static void BindDecimal(Dictionary<string, object> filters, string key, string altKey, Action<decimal> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        if (FilterValueUtil.TryParseDecimal(raw, out var parsed))
            apply(parsed);
    }

    protected static void BindDate(Dictionary<string, object> filters, string key, string altKey, Action<DateOnly> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        if (FilterValueUtil.TryParseDate(raw, out var parsed))
            apply(parsed);
    }

    protected static void BindGuidList(Dictionary<string, object> filters, string key, string altKey, Action<List<Guid>> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        var ids = FilterValueUtil.ParseGuidList(raw);
        if (ids.Count > 0)
            apply(ids);
    }

    protected static void BindStringList(Dictionary<string, object> filters, string key, string altKey, Action<List<string>> apply)
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        var values = FilterValueUtil.ParseStringList(raw);
        if (values.Count > 0)
            apply(values);
    }

    protected static void BindEnumList<TEnum>(Dictionary<string, object> filters, string key, string altKey, Action<List<TEnum>> apply)
        where TEnum : struct, Enum
    {
        if (!FilterValueUtil.TryTakeRaw(filters, key, altKey, out var raw))
            return;

        var values = FilterValueUtil.ParseEnumList<TEnum>(raw);
        if (values.Count > 0)
            apply(values);
    }

    protected static List<Guid> ParseGuidList(object? raw) => FilterValueUtil.ParseGuidList(raw);

    protected static List<TEnum> ParseEnumList<TEnum>(object? raw) where TEnum : struct, Enum
        => FilterValueUtil.ParseEnumList<TEnum>(raw);
}
