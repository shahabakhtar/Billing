using AutoMapper;
using AutoMapper.QueryableExtensions;
using Billing.Application.Abstractions;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications.Interface;
using Billing.Core.Domain.Common;
using Billing.Infrastructure.Injectors;
using Billing.Infrastructure.Validation;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace Billing.Infrastructure.Persistence.Repositories;

public class GenericRepository<TEntity> : IGenericRepository<TEntity> where TEntity : class, IEntity
{
    protected BaseInjector<TEntity> _baseInjector;
    protected AppDbContext _context;

    public GenericRepository(BaseInjector<TEntity> baseInjector)
    {
        _baseInjector = baseInjector;
        _context = _baseInjector.Context;
    }

    public DbSet<TEntity> DbSet()
    {
        return _context.Set<TEntity>();
    }

    #region "Queryable"
    public IQueryable<TEntity> GetQueryable()
    {
        return _context.Set<TEntity>();
    }

    public IQueryable<TEntity> GetQueryable(params string[] includes)
    {
        IQueryable<TEntity> query = _context.Set<TEntity>();
        foreach (var include in includes)
            query = query.Include(include);
        return query;
    }

    public IQueryable<TEntity> GetQueryable(Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return includes(_context.Set<TEntity>());
    }

    public virtual IQueryable<TEntity> ApplySpecification(ISpecification<TEntity> specification)
    {
        IQueryable<TEntity> query = GetQueryable();

        if (specification.IgnoreQueryFilters)
            query = query.IgnoreQueryFilters();

        if (specification.AsNoTracking)
            query = query.AsNoTracking();

        if (specification.IgnoreQueryFilters
            && !specification.IncludeSoftDeleted
            && typeof(ISoftDelete).IsAssignableFrom(typeof(TEntity)))
        {
            query = query.Where(entity => EF.Property<DateTime?>(entity, nameof(ISoftDelete.DeletedAt)) == null);
        }

        return specification.BuildQuery(query);
    }
    #endregion

    #region "Specification"
    public virtual async Task<TEntity?> GetBySpec(ISpecification<TEntity> specification)
    {
        return await ApplySpecification(specification).FirstOrDefaultAsync();
    }

    public virtual Task<bool> AnyBySpec(ISpecification<TEntity> specification)
    {
        return ApplySpecification(specification).AnyAsync();
    }

    public virtual async Task<List<TEntity>> GetListBySpec(ISpecification<TEntity> specification)
    {
        return await ApplySpecification(specification).ToListAsync();
    }

    public virtual async Task<PaginatedResponse<TEntity>> GetPaginatedListBySpec(ISpecification<TEntity> specification, PaginationRequest request)
    {
        return await GetPaginatedAsync(request, ApplySpecification(specification));
    }

    public virtual async Task<TResult?> GetBySpec<TResult>(ISpecification<TEntity> specification, Expression<Func<TEntity, TResult>> selector)
    {
        return await ApplySpecification(specification).Select(selector).FirstOrDefaultAsync();
    }

    public virtual async Task<List<TResult>> GetListBySpec<TResult>(ISpecification<TEntity> specification, Expression<Func<TEntity, TResult>> selector)
    {
        return await ApplySpecification(specification).Select(selector).ToListAsync();
    }

    public virtual async Task<PaginatedResponse<TResult>> GetPaginatedListBySpec<TResult>(
        ISpecification<TEntity> specification,
        PaginationRequest request,
        Expression<Func<TEntity, TResult>> selector)
    {
        return await GetPaginatedProjectedAsync(request, ApplySpecification(specification), selector);
    }

    public virtual async Task<TResult?> GetBySpec<TResult>(ISpecification<TEntity> specification, IConfigurationProvider configuration)
    {
        return await ApplySpecification(specification).ProjectTo<TResult>(configuration).FirstOrDefaultAsync();
    }

    public virtual async Task<List<TResult>> GetListBySpec<TResult>(ISpecification<TEntity> specification, IConfigurationProvider configuration)
    {
        return await ApplySpecification(specification).ProjectTo<TResult>(configuration).ToListAsync();
    }

    public virtual async Task<PaginatedResponse<TResult>> GetPaginatedListBySpec<TResult>(
        ISpecification<TEntity> specification,
        PaginationRequest request,
        IConfigurationProvider configuration)
    {
        return await GetPaginatedProjectedAsync(request, ApplySpecification(specification), query => query.ProjectTo<TResult>(configuration));
    }
    #endregion

    #region "Pagination"
    public virtual async Task<PaginatedResponse<TEntity>> GetPaginatedList(PaginationRequest request)
    {
        return await GetPaginatedAsync(request, GetQueryable());
    }

    public virtual async Task<PaginatedResponse<TEntity>> GetPaginatedList(PaginationRequest request, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return await GetPaginatedAsync(request, GetQueryable(includes));
    }

    public virtual async Task<PaginatedResponse<T>> GetPaginatedList<T>(PaginationRequest request, IQueryable<T> source) where T : IEntity
    {
        return await GetPaginatedAsync(request, source);
    }

    public virtual async Task<PaginatedResponse<TResult>> GetPaginatedList<TEntitySource, TResult>(
        PaginationRequest request,
        IQueryable<TEntitySource> source,
        Expression<Func<TEntitySource, TResult>> selector) where TEntitySource : class, IEntity
    {
        return await GetPaginatedProjectedAsync(request, source, selector);
    }

    private async Task<PaginatedResponse<TSource>> GetPaginatedAsync<TSource>(PaginationRequest request, IQueryable<TSource> source)
        where TSource : IEntity
    {
        var predicate = request.GetPredicate<TSource>();
        var filtered = source.Where(predicate);
        var totalItems = await filtered.CountAsync();
        var items = await filtered
            .ApplySorting(request)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();
        return new PaginatedResponse<TSource>(items, totalItems, request.PageNumber, request.PageSize);
    }

    private async Task<PaginatedResponse<TResult>> GetPaginatedProjectedAsync<TSource, TResult>(
        PaginationRequest request,
        IQueryable<TSource> source,
        Expression<Func<TSource, TResult>> selector) where TSource : IEntity
    {
        var predicate = request.GetPredicate<TSource>();
        var filtered = source.Where(predicate);
        var totalItems = await filtered.CountAsync();
        var items = await filtered
            .ApplySorting(request)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(selector)
            .ToListAsync();
        return new PaginatedResponse<TResult>(items, totalItems, request.PageNumber, request.PageSize);
    }

    private async Task<PaginatedResponse<TResult>> GetPaginatedProjectedAsync<TResult>(
        PaginationRequest request,
        IQueryable<TEntity> source,
        Func<IQueryable<TEntity>, IQueryable<TResult>> project)
    {
        var predicate = request.GetPredicate<TEntity>();
        var filtered = source.Where(predicate);
        var totalItems = await filtered.CountAsync();
        var pageQuery = filtered
            .ApplySorting(request)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize);
        var items = await project(pageQuery).ToListAsync();
        return new PaginatedResponse<TResult>(items, totalItems, request.PageNumber, request.PageSize);
    }
    #endregion

    #region "Get"
    public virtual async Task<TEntity> Get(Guid id)
    {
        return await Get(id, Array.Empty<string>());
    }

    public virtual async Task<TEntity> Get(Guid id, params string[] includes)
    {
        return (await GetQueryable(includes).SingleOrDefaultAsync(item => item.Id == id))!;
    }

    public virtual async Task<TEntity> Get(Guid id, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return (await GetQueryable(includes).SingleOrDefaultAsync(item => item.Id == id))!;
    }

    public virtual async Task<List<TEntity>> GetAll()
    {
        return await _context.Set<TEntity>().ToListAsync();
    }

    public virtual async Task<List<TEntity>> GetAll(params string[] includes)
    {
        return await GetQueryable(includes).ToListAsync();
    }

    public virtual async Task<List<TEntity>> GetAll(Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return await GetQueryable(includes).ToListAsync();
    }
    #endregion

    #region "Any"
    public virtual async Task<bool> Any(Expression<Func<TEntity, bool>> predicate)
    {
        return await GetQueryable().AnyAsync(predicate);
    }

    public virtual async Task<bool> Any(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return await GetQueryable(includes).AnyAsync(predicate);
    }
    #endregion

    #region "GetOrDefault"
    public virtual async Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate)
    {
        return (await SingleOrDefaultCore(predicate))!;
    }

    public virtual async Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return (await GetQueryable(includes).SingleOrDefaultAsync(predicate))!;
    }

    public async Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return (await SingleOrDefaultCore(predicate, includes))!;
    }

    public virtual async Task<TEntity?> SingleOrDefaultCore(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return await GetQueryable(includes).SingleOrDefaultAsync(predicate);
    }

    public virtual async Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate)
    {
        return (await FirstOrDefaultCore(predicate, Array.Empty<string>()))!;
    }

    public virtual async Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return (await GetQueryable(includes).FirstOrDefaultAsync(predicate))!;
    }

    public async Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return (await FirstOrDefaultCore(predicate, includes))!;
    }

    public virtual async Task<TEntity?> FirstOrDefaultCore(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return await GetQueryable(includes).FirstOrDefaultAsync(predicate);
    }
    #endregion

    #region "Misc"
    public Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction BeginTransaction()
    {
        return _context.Database.BeginTransaction();
    }

    public virtual async Task<int> Count(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return await GetQueryable(includes).CountAsync(predicate);
    }

    public virtual async Task<bool> Exists(Guid id)
    {
        return await Exists(entity => entity.Id == id);
    }

    public virtual async Task<bool> Exists(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return await Count(predicate, includes) > 0;
    }

    public virtual async Task<T> Max<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes)
    {
        return await GetQueryable(includes).Where(where).MaxAsync(select);
    }

    public virtual async Task<T> Min<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes)
    {
        return await GetQueryable(includes).Where(where).MinAsync(select);
    }
    #endregion

    #region "Select"
    public virtual async Task<List<T>> Select<T>(Expression<Func<TEntity, T>> selector)
    {
        return await _context.Set<TEntity>().Select(selector).ToListAsync();
    }

    public virtual async Task<List<T>> Select<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes)
    {
        return await GetQueryable(includes).Where(where).Select(select).ToListAsync();
    }

    public virtual async Task<T> SelectFirst<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes)
    {
        return (await GetQueryable(includes).Where(where).Select(select).FirstOrDefaultAsync())!;
    }
    #endregion

    #region "Where"
    public virtual async Task<List<TEntity>> Where(Expression<Func<TEntity, bool>> predicate, params string[] includes)
    {
        return await GetQueryable(includes).Where(predicate).ToListAsync();
    }

    public virtual async Task<List<TEntity>> Where(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes)
    {
        return await GetQueryable(includes).Where(predicate).ToListAsync();
    }
    #endregion

    #region "Add"
    public virtual async Task<TEntity> Add(TEntity entity)
    {
        await ValidateEntity(entity);
        _context.Set<TEntity>().Add(entity);
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task<TEntity> Add(TEntity entity, Action<TEntity, AppDbContext> callback)
    {
        await ValidateEntity(entity);
        _context.Set<TEntity>().Add(entity);
        callback(entity, _context);
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task<T> Add<T>(T entity) where T : class, IEntity
    {
        await ValidateEntity(entity);
        await _context.Set<T>().AddAsync(entity);
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task<List<T>> AddRange<T>(List<T> entities) where T : class, IEntity
    {
        foreach (var entity in entities)
            await ValidateEntity(entity);

        await _context.Set<T>().AddRangeAsync(entities);
        await _context.SaveChangesAsync();
        return entities;
    }
    #endregion

    #region "Update"
    public virtual async Task<TEntity> Update(TEntity entity)
    {
        await ValidateEntity(entity);
        _context.Entry(entity).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task<T> Update<T>(T entity) where T : class, IEntity
    {
        _context.Entry(entity).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task<List<T>> UpdateRange<T>(List<T> entities) where T : class, IEntity
    {
        foreach (var entity in entities)
            await ValidateEntity(entity);

        _context.UpdateRange(entities);
        await _context.SaveChangesAsync();
        return entities;
    }

    public void UpdateProperty(object entity, string propertyName, string newValue)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var propertyInfo = entity.GetType().GetProperty(propertyName);
        if (propertyInfo == null)
            throw new ArgumentException($"Property '{propertyName}' not found.");

        propertyInfo.SetValue(entity, ConvertValue(propertyInfo.PropertyType, newValue));
    }
    #endregion

    #region "Delete"
    public virtual async Task<TEntity?> Delete(Guid id)
    {
        var entity = await _context.Set<TEntity>().FindAsync(id);
        if (entity == null)
            throw new Exception("Entity not found");

        _context.Set<TEntity>().Remove(entity);
        await _context.SaveChangesAsync();
        return entity;
    }

    public virtual async Task DeleteMuliple(IEnumerable<TEntity> entities)
    {
        var list = entities?.ToList() ?? [];
        if (list.Count == 0)
            return;

        _context.Set<TEntity>().RemoveRange(list);
        await _context.SaveChangesAsync();
    }

    public virtual async Task<T> Delete<T>(T entity) where T : class, IEntity
    {
        _context.Set<T>().Remove(entity);
        await _context.SaveChangesAsync();
        return entity;
    }

    public async Task<TEntity> Find(Expression<Func<TEntity, bool>> expression)
    {
        return await _context.Set<TEntity>().Where(expression).FirstOrDefaultAsync()
            ?? throw new Exception("Item not found");
    }
    #endregion

    #region "Helpers"
    private static object? ConvertValue(Type targetType, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            if (Nullable.GetUnderlyingType(targetType) != null)
                return null;
            throw new ArgumentException("Cannot assign an empty value to a non-nullable type.");
        }

        var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (underlyingType.IsEnum)
            return Enum.Parse(underlyingType, value, ignoreCase: true);

        var converter = TypeDescriptor.GetConverter(underlyingType);
        if (converter.CanConvertFrom(typeof(string)))
            return converter.ConvertFromString(null, CultureInfo.InvariantCulture, value);

        throw new InvalidOperationException($"Unsupported property type: {targetType.FullName}");
    }

    public async Task ValidateEntity<T>(T entity) where T : class, IEntity
    {
        var uniqueValidator = new GenericEntityValidator<T>(_context);
        var validationResult = await uniqueValidator.ValidateAsync(entity);
        if (!validationResult.IsValid)
            throw new ModelValidationException(validationResult.Errors.Select(error => error.ErrorMessage).ToList());
    }
    #endregion
}
