using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class AuditLogRepository<TUser> : BaseRepository<AuditLog, TUser>, IAuditLogRepository where TUser : BaseAuthUser
{
    public AuditLogRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId)
    {
        return await _context.AuditLogs
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.Timestamp)
            .ToListAsync();
    }

    public async Task<PagedResult<AuditLog>> QueryAsync(AuditLogQuery query)
    {
        var q = BuildQuery(query).OrderByDescending(l => l.Timestamp);
        return await GetPagedResultAsync(q, query.Page, query.PageSize);
    }

    public Task<int> DeleteOlderThanAsync(DateTime before, int chunkSize) =>
        DeleteChunkAsync(_dbSet.Where(l => l.Timestamp < before).OrderBy(l => l.Timestamp), chunkSize);

    private IQueryable<AuditLog> BuildQuery(AuditLogQuery query)
    {
        var q = _context.AuditLogs.AsQueryable();

        if (query.UserId.HasValue)
            q = q.Where(l => l.UserId == query.UserId.Value);

        if (!string.IsNullOrWhiteSpace(query.ActionType))
            q = q.Where(l => l.ActionType == query.ActionType);

        if (!string.IsNullOrWhiteSpace(query.EntityName))
            q = q.Where(l => l.EntityName == query.EntityName);

        if (!string.IsNullOrWhiteSpace(query.EntityId))
            q = q.Where(l => l.EntityId == query.EntityId);

        if (!string.IsNullOrWhiteSpace(query.IPAddress))
            q = q.Where(l => l.IPAddress == query.IPAddress);

        if (!string.IsNullOrWhiteSpace(query.Identifier))
            q = q.Where(l => l.Identifier != null && l.Identifier.Contains(query.Identifier));

        if (query.IsSuccess.HasValue)
            q = q.Where(l => l.IsSuccess == query.IsSuccess.Value);

        if (query.From.HasValue)
            q = q.Where(l => l.Timestamp >= query.From.Value);

        if (query.To.HasValue)
            q = q.Where(l => l.Timestamp <= query.To.Value);

        return q;
    }
}
