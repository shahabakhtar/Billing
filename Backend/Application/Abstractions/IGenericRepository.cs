using AutoMapper;
using Billing.Application.Pagination;
using Billing.Application.Specifications.Interface;
using Billing.Core.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage;
using System.Linq.Expressions;

namespace Billing.Application.Abstractions;

public interface IGenericRepository<TEntity> where TEntity : class, IEntity
{
    #region "Queryable"
    IQueryable<TEntity> GetQueryable();
    IQueryable<TEntity> GetQueryable(params string[] includes);
    IQueryable<TEntity> GetQueryable(Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    #endregion

    #region "Get"
    Task<TEntity> Get(Guid id, params string[] includes);
    Task<TEntity> Get(Guid id);
    Task<TEntity> Get(Guid id, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    Task<List<TEntity>> GetAll();
    Task<List<TEntity>> GetAll(params string[] includes);
    Task<List<TEntity>> GetAll(Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    #endregion

    #region "Any"
    Task<bool> Any(Expression<Func<TEntity, bool>> predicate);
    Task<bool> Any(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    #endregion

    #region "GetOrDefault"
    Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate);
    Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate, params string[] includes);
    Task<TEntity> SingleOrDefault(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate);
    Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    Task<TEntity> FirstOrDefault(Expression<Func<TEntity, bool>> predicate, params string[] includes);
    #endregion

    #region "Misc"
    IDbContextTransaction BeginTransaction();
    Task<int> Count(Expression<Func<TEntity, bool>> predicate, params string[] includes);
    Task<bool> Exists(Expression<Func<TEntity, bool>> predicate, params string[] includes);
    Task<T> Max<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes);
    #endregion

    #region "Select"
    Task<List<T>> Select<T>(Expression<Func<TEntity, T>> selector);
    Task<List<T>> Select<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes);
    Task<T> SelectFirst<T>(Expression<Func<TEntity, T>> select, Expression<Func<TEntity, bool>> where, params string[] includes);
    #endregion

    #region "Where"
    Task<List<TEntity>> Where(Expression<Func<TEntity, bool>> predicate, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    Task<List<TEntity>> Where(Expression<Func<TEntity, bool>> predicate, params string[] includes);
    #endregion

    #region "Add"
    Task<TEntity> Add(TEntity entity);
    Task<T> Add<T>(T entity) where T : class, IEntity;
    Task<List<T>> AddRange<T>(List<T> entities) where T : class, IEntity;
    #endregion

    #region "Update"
    Task<TEntity> Update(TEntity entity);
    Task<T> Update<T>(T entity) where T : class, IEntity;
    Task<List<T>> UpdateRange<T>(List<T> entities) where T : class, IEntity;
    #endregion

    #region "Delete"
    Task<TEntity?> Delete(Guid id);
    Task DeleteMuliple(IEnumerable<TEntity> entities);
    Task<T> Delete<T>(T entity) where T : class, IEntity;
    #endregion

    #region "Pagination"
    Task<PaginatedResponse<TEntity>> GetPaginatedList(PaginationRequest request);
    Task<PaginatedResponse<TEntity>> GetPaginatedList(PaginationRequest request, Func<IQueryable<TEntity>, IQueryable<TEntity>> includes);
    Task<PaginatedResponse<T>> GetPaginatedList<T>(PaginationRequest request, IQueryable<T> source) where T : IEntity;
    Task<PaginatedResponse<TResult>> GetPaginatedList<TEntitySource, TResult>(PaginationRequest request, IQueryable<TEntitySource> source, Expression<Func<TEntitySource, TResult>> selector) where TEntitySource : class, IEntity;
    #endregion

    #region "Specification"
    Task<TEntity?> GetBySpec(ISpecification<TEntity> specification);
    Task<bool> AnyBySpec(ISpecification<TEntity> specification);
    Task<List<TEntity>> GetListBySpec(ISpecification<TEntity> specification);
    Task<PaginatedResponse<TEntity>> GetPaginatedListBySpec(ISpecification<TEntity> specification, PaginationRequest request);

    Task<TResult?> GetBySpec<TResult>(ISpecification<TEntity> specification, Expression<Func<TEntity, TResult>> selector);
    Task<List<TResult>> GetListBySpec<TResult>(ISpecification<TEntity> specification, Expression<Func<TEntity, TResult>> selector);
    Task<PaginatedResponse<TResult>> GetPaginatedListBySpec<TResult>(ISpecification<TEntity> specification, PaginationRequest request, Expression<Func<TEntity, TResult>> selector);

    Task<TResult?> GetBySpec<TResult>(ISpecification<TEntity> specification, IConfigurationProvider configuration);
    Task<List<TResult>> GetListBySpec<TResult>(ISpecification<TEntity> specification, IConfigurationProvider configuration);
    Task<PaginatedResponse<TResult>> GetPaginatedListBySpec<TResult>(ISpecification<TEntity> specification, PaginationRequest request, IConfigurationProvider configuration);
    #endregion
}
