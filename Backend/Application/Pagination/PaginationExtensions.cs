using Billing.Core.Domain.Common;
using LinqKit;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;

namespace Billing.Application.Pagination;

public static class PaginationExtensions
{
    public static ExpressionStarter<TEntity> GetPredicate<TEntity>(this PaginationRequest request)
    {
        var predicate = PredicateBuilder.New<TEntity>(true);

        if (!string.IsNullOrEmpty(request.SearchTerm) && request.SearchProps?.Any() == true)
        {
            var validProps = GetValidProps<TEntity>(request.SearchProps);
            var searchTerm = request.SearchTerm.ToLower();

            foreach (var prop in validProps)
            {
                if (IsNestedProperty(prop))
                {
                    var param = Expression.Parameter(typeof(TEntity), "x");
                    Expression current = param;
                    Type currentType = typeof(TEntity);

                    bool isValidPath = true;

                    foreach (var part in prop.Split('.'))
                    {
                        var propertyInfo = currentType.GetProperty(part, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                        if (propertyInfo == null)
                        {
                            isValidPath = false;
                            break;
                        }

                        current = Expression.Property(current, propertyInfo);
                        currentType = propertyInfo.PropertyType;
                    }

                    if (!isValidPath)
                        continue;

                    if (current.Type != typeof(string))
                        continue;

                    var toLowerCall = Expression.Call(current, typeof(string).GetMethod("ToLower", Type.EmptyTypes)!);
                    var searchConst = Expression.Constant(searchTerm);
                    var containsCall = Expression.Call(toLowerCall, typeof(string).GetMethod("Contains", new[] { typeof(string) })!, searchConst);

                    var lambda = Expression.Lambda<Func<TEntity, bool>>(containsCall, param);
                    predicate = predicate.Or(lambda);
                }
                else
                {
                    predicate = predicate.Or(x => (EF.Property<string>(x!, prop) ?? string.Empty).Contains(searchTerm));
                }
            }
        }

        predicate = predicate.ApplyFilters(request);
        return predicate;
    }

    public static ExpressionStarter<TEntity> ApplyFilters<TEntity>(this ExpressionStarter<TEntity> predicate, PaginationRequest request)
    {
        if (request.Filters != null)
        {
            foreach (var filter in request.Filters)
            {
                var propName = filter.Key;
                var filterValue = filter.Value;

                if (filterValue == null) continue;
                if (IsEmptyFilterValue(filterValue)) continue;

                try
                {
                    var parameter = Expression.Parameter(typeof(TEntity), "x");
                    Expression nullSafeCheck;
                    var property = GetSafeNestedPropertyExpression(parameter, propName, out nullSafeCheck);
                    Expression? condition = null;

                    var propertyType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;

                    if (TryGetFilterValueList(filterValue, out var rawValues))
                    {
                        if (rawValues.Count == 0) continue;

                        var convertedValues = rawValues
                            .Select(v => ConvertFilterValue(v, propertyType))
                            .Where(v => v != null)
                            .Distinct()
                            .ToList();

                        if (convertedValues.Count == 0) continue;

                        condition = BuildContainsCondition(property, propertyType, convertedValues, nullSafeCheck);
                    }
                    else if (propertyType == typeof(string))
                    {
                        var toLower = Expression.Call(property, "ToLower", null);
                        var filterToLower = Expression.Call(Expression.Constant(filterValue.ToString()), "ToLower", null);
                        condition = Expression.Call(toLower, typeof(string).GetMethod("Contains", new[] { typeof(string) })!, filterToLower);
                        condition = Expression.AndAlso(nullSafeCheck, condition);
                    }
                    else if (propertyType == typeof(DateTime))
                    {
                        Expression? startCondition = null, endCondition = null;

                        if (filterValue is JsonElement jsonElement && jsonElement.ValueKind == JsonValueKind.Object)
                        {
                            if (TryGetFilterDate(jsonElement, "Item1", false, out var startDate, out _))
                                startCondition = Expression.GreaterThanOrEqual(property, Expression.Constant(startDate, property.Type));
                            if (TryGetFilterDate(jsonElement, "Item2", true, out var endDate, out var exclusiveUpper))
                                endCondition = exclusiveUpper
                                    ? Expression.LessThan(property, Expression.Constant(endDate, property.Type))
                                    : Expression.LessThanOrEqual(property, Expression.Constant(endDate, property.Type));

                            if (startCondition != null && endCondition != null)
                                condition = Expression.AndAlso(startCondition, endCondition);
                            else
                                condition = startCondition ?? endCondition;
                        }
                        else
                        {
                            string isoDate = filterValue.ToString()!;
                            DateTimeOffset dto = DateTimeOffset.Parse(isoDate);
                            DateTime exactDate = dto.UtcDateTime;

                            var hasValue = Expression.Property(property, "HasValue");
                            var notNull = Expression.Equal(hasValue, Expression.Constant(true));

                            condition = Expression.AndAlso(
                                notNull,
                                Expression.Equal(
                                    Expression.Property(Expression.Property(property, "Value"), "Date"),
                                    Expression.Constant(exactDate.Date, typeof(DateTime))
                                )
                            );
                        }
                        if (condition != null)
                        {
                            condition = Expression.AndAlso(nullSafeCheck, condition);
                        }
                    }
                    else
                    {
                        var convertedValue = ConvertFilterValue(filterValue, propertyType);
                        var constant = Expression.Constant(convertedValue, property.Type);
                        condition = Expression.Equal(property, constant);
                        condition = Expression.AndAlso(nullSafeCheck, condition);
                    }

                    if (condition != null)
                    {
                        var lambda = Expression.Lambda<Func<TEntity, bool>>(condition, parameter);
                        predicate = predicate.And(lambda);
                    }
                }
                catch (Exception ex)
                {
                    throw new Exception($"Failed to process filter '{propName}' with value '{filterValue}'.", ex);
                }
            }
        }

        return predicate;
    }

    private static bool IsEmptyFilterValue(object filterValue)
    {
        if (filterValue is JsonElement jsonElement)
        {
            return jsonElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                || (jsonElement.ValueKind == JsonValueKind.Array && jsonElement.GetArrayLength() == 0)
                || (jsonElement.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(jsonElement.GetString()));
        }

        if (filterValue is System.Collections.IEnumerable enumerable and not string)
            return !enumerable.Cast<object>().Any();

        if (filterValue is string text)
            return string.IsNullOrWhiteSpace(text);

        return false;
    }

    private static bool TryGetFilterValueList(object filterValue, out List<object> values)
    {
        values = new List<object>();

        if (filterValue is JsonElement jsonElement)
        {
            if (jsonElement.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var item in jsonElement.EnumerateArray())
            {
                if (item.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                    continue;
                values.Add(item);
            }

            return true;
        }

        if (filterValue is System.Collections.IEnumerable enumerable and not string)
        {
            foreach (var item in enumerable)
            {
                if (item == null) continue;
                values.Add(item);
            }

            return true;
        }

        return false;
    }

    private static object ConvertFilterValue(object filterValue, Type propertyType)
    {
        var raw = filterValue is JsonElement jsonElement
            ? jsonElement.ValueKind switch
            {
                JsonValueKind.String => jsonElement.GetString(),
                JsonValueKind.Number => jsonElement.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => jsonElement.ToString()
            }
            : filterValue.ToString();

        if (propertyType.IsEnum)
            return Enum.Parse(propertyType, raw!);
        if (propertyType == typeof(Guid))
            return Guid.Parse(raw!);
        if (propertyType == typeof(bool))
            return bool.Parse(raw!);
        if (propertyType == typeof(int))
            return int.Parse(raw!);

        return Convert.ChangeType(raw, propertyType)!;
    }

    private static Expression BuildContainsCondition(
        Expression property,
        Type propertyType,
        List<object> convertedValues,
        Expression nullSafeCheck)
    {
        var listType = typeof(List<>).MakeGenericType(propertyType);
        var typedList = Activator.CreateInstance(listType)!;
        var addMethod = listType.GetMethod("Add")!;

        foreach (var value in convertedValues)
            addMethod.Invoke(typedList, new[] { value });

        var containsMethod = listType.GetMethod("Contains", new[] { propertyType })!;
        Expression valueExpression = property;
        Expression precondition = nullSafeCheck;

        if (Nullable.GetUnderlyingType(property.Type) != null)
        {
            var hasValue = Expression.Property(property, "HasValue");
            valueExpression = Expression.Property(property, "Value");
            precondition = Expression.AndAlso(nullSafeCheck, hasValue);
        }

        var containsCall = Expression.Call(Expression.Constant(typedList), containsMethod, valueExpression);
        return Expression.AndAlso(precondition, containsCall);
    }

    public static IQueryable<TEntity> ApplySorting<TEntity>(
        this IQueryable<TEntity> query,
        PaginationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SortBy))
            return query;

        var sortBy = request.SortBy.Trim();

        var parameter = Expression.Parameter(typeof(TEntity), "x");

        Expression propertyExpression = parameter;
        Type currentType = typeof(TEntity);

        foreach (var part in sortBy.Split('.'))
        {
            var propertyInfo = currentType.GetProperty(
                part,
                BindingFlags.Public |
                BindingFlags.Instance |
                BindingFlags.IgnoreCase);

            if (propertyInfo == null)
                return query;

            propertyExpression = Expression.Property(
                propertyExpression,
                propertyInfo);

            currentType = propertyInfo.PropertyType;
        }

        var lambda = Expression.Lambda(
            propertyExpression,
            parameter);

        var descending = string.Equals(
            request.SortMode,
            "desc",
            StringComparison.OrdinalIgnoreCase);

        var methodName = descending
            ? nameof(Queryable.OrderByDescending)
            : nameof(Queryable.OrderBy);

        var expression = Expression.Call(
            typeof(Queryable),
            methodName,
            new[]
            {
                typeof(TEntity),
                propertyExpression.Type
            },
            query.Expression,
            Expression.Quote(lambda));

        return query.Provider.CreateQuery<TEntity>(expression);
    }

    private static bool TryGetFilterDate(JsonElement element, string name, bool isEnd, out DateTime value, out bool exclusiveUpper)
    {
        value = default;
        exclusiveUpper = false;

        if (!element.TryGetProperty(name, out var node) || node.ValueKind != JsonValueKind.String)
            return false;

        var raw = node.GetString();
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            if (isEnd)
            {
                value = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
                exclusiveUpper = true;
            }
            else
            {
                value = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            }

            return true;
        }

        if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
            return false;

        value = dto.UtcDateTime;
        return true;
    }

    public static Expression GetSafeNestedPropertyExpression(Expression parameter, string propertyPath, out Expression nullSafeExpression)
    {
        var parts = propertyPath.Split('.');
        Expression current = parameter;
        Expression? nullCheck = null;

        foreach (var part in parts)
        {
            current = Expression.Property(current, part);

            if (!current.Type.IsValueType || Nullable.GetUnderlyingType(current.Type) != null)
            {
                var nullCheckForCurrent = Expression.NotEqual(
                    current,
                    Expression.Constant(null, current.Type)
                );

                nullCheck = nullCheck != null
                    ? Expression.AndAlso(nullCheck, nullCheckForCurrent)
                    : nullCheckForCurrent;
            }
        }

        nullSafeExpression = nullCheck ?? Expression.Constant(true);
        return current;
    }

    public static MemberExpression GetNestedPropertyExpression(Expression parameter, string propertyPath)
    {
        var parts = propertyPath.Split('.');
        Expression current = parameter;

        foreach (var part in parts)
        {
            current = Expression.Property(current, part);
        }

        return (MemberExpression)current;
    }

    public static async Task<PaginatedResponse<TEntity>> GetPaginatedResponse<TEntity>
    (this PaginationRequest request, IQueryable<TEntity> source) where TEntity : IEntity
    {
        var predicate = request.GetPredicate<TEntity>();
        var filtered = source.Where(predicate);
        var totalItems = await filtered.CountAsync();
        var items = await filtered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();
        return new PaginatedResponse<TEntity>(items, totalItems, request.PageNumber, request.PageSize);
    }

    public static async Task<PaginatedResponse<TResult>> GetPaginatedResponse<TEntity, TResult>
    (this PaginationRequest request, IQueryable<TEntity> source, Expression<Func<TEntity, TResult>> selector) where TEntity : IEntity
    {
        var predicate = request.GetPredicate<TEntity>();
        var filtered = source.Where(predicate);
        var totalItems = await filtered.CountAsync();
        var items = await filtered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(selector)
            .ToListAsync();
        return new PaginatedResponse<TResult>(items, totalItems, request.PageNumber, request.PageSize);
    }

    public static ExpressionStarter<TEntity> GetSearchPredicate<TEntity>(this PaginationRequest request)
    {
        var predicate = PredicateBuilder.New<TEntity>(true);

        if (!string.IsNullOrEmpty(request.SearchTerm) && request.SearchProps?.Any() == true)
        {
            var searchTerm = request.SearchTerm.ToLower();

            foreach (var propPath in request.SearchProps)
            {
                try
                {
                    var param = Expression.Parameter(typeof(TEntity), "x");
                    Expression current = param;

                    foreach (var part in propPath.Split('.'))
                    {
                        current = Expression.PropertyOrField(current, part);
                    }

                    var toString = Expression.Call(
                        Expression.Coalesce(
                            Expression.Call(current, typeof(object).GetMethod("ToString")!),
                            Expression.Constant(string.Empty)
                        ),
                        typeof(string).GetMethod("ToLower", Type.EmptyTypes)!
                    );

                    var searchConst = Expression.Constant(searchTerm);
                    var containsCall = Expression.Call(toString, typeof(string).GetMethod("Contains", new[] { typeof(string) })!, searchConst);

                    var lambda = Expression.Lambda<Func<TEntity, bool>>(containsCall, param);
                    predicate = predicate.Or(lambda);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to build predicate for path '{propPath}': {ex.Message}");
                }
            }
        }

        return predicate;
    }

    public static List<string> GetValidProps<TEntity>(IEnumerable<string> props)
    {
        var validNestedProps = props.Where(propPath => IsValidNestedProperty(typeof(TEntity), propPath)).ToList();
        return validNestedProps;
    }

    public static bool IsValidNestedProperty(Type type, string propertyPath)
    {
        foreach (var part in propertyPath.Split('.'))
        {
            var prop = type.GetProperty(part, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop == null)
                return false;

            if (prop.GetCustomAttribute<NotMappedAttribute>() != null)
                return false;

            if (prop.SetMethod == null && !prop.PropertyType.IsClass)
                return false;

            type = prop.PropertyType;
        }
        return true;
    }

    public static bool IsNestedProperty(string prop)
    {
        return prop.Contains(".");
    }
}
