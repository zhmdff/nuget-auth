using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Zhmdff.Auth.Repositories;

public abstract class BaseRepository<TEntity, TUser> where TEntity : class where TUser : BaseAuthUser
{
    protected readonly AuthDbContext<TUser> _context;
    protected readonly DbSet<TEntity> _dbSet;

    protected BaseRepository(AuthDbContext<TUser> context)
    {
        _context = context;
        _dbSet = _context.Set<TEntity>();
    }

    public virtual async Task<TEntity?> GetByIdAsync(Guid id)
    {
        return await _dbSet.FindAsync(id);
    }

    public virtual async Task<TEntity> CreateAsync(TEntity entity)
    {
        await _dbSet.AddAsync(entity);
        return entity;
    }

    public virtual async Task UpdateAsync(TEntity entity)
    {
        _dbSet.Update(entity);
        await Task.CompletedTask;
    }

    public virtual async Task DeleteAsync(TEntity entity)
    {
        _dbSet.Remove(entity);
        await Task.CompletedTask;
    }

    protected async Task<int> DeleteChunkAsync(IQueryable<TEntity> query, int chunkSize)
    {
        var rows = await query.Take(chunkSize).ToListAsync();
        _dbSet.RemoveRange(rows);
        await _context.SaveChangesAsync();
        return rows.Count;
    }

    protected virtual async Task<PagedResult<TEntity>> GetPagedResultAsync(
        IQueryable<TEntity> query,
        int page,
        int pageSize,
        Expression<Func<TEntity, bool>>? searchPredicate = null)
    {
        if (searchPredicate != null)
        {
            query = query.Where(searchPredicate);
        }

        var total = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<TEntity>(items, total, page, pageSize);
    }
}