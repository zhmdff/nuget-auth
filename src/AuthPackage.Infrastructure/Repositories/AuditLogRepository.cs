using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthPackage.Infrastructure.Repositories;

public class AuditLogRepository<TUser> : IAuditLogRepository where TUser : BaseAuthUser
{
    private readonly AuthDbContext<TUser> _context;

    public AuditLogRepository(AuthDbContext<TUser> context)
    {
        _context = context;
    }

    public async Task CreateAsync(AuditLog log)
    {
        _context.AuditLogs.Add(log);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId)
    {
        return await _context.AuditLogs
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.Timestamp)
            .ToListAsync();
    }

    public async Task<IEnumerable<AuditLog>> QueryAsync(AuditLogQuery query)
    {
        var q = BuildQuery(query);
        return await q
            .OrderByDescending(l => l.Timestamp)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();
    }

    public async Task<int> CountAsync(AuditLogQuery query)
    {
        return await BuildQuery(query).CountAsync();
    }

    private IQueryable<AuditLog> BuildQuery(AuditLogQuery query)
    {
        var q = _context.AuditLogs.AsQueryable();

        if (query.UserId.HasValue)
            q = q.Where(l => l.UserId == query.UserId.Value);

        if (!string.IsNullOrWhiteSpace(query.ActionType))
            q = q.Where(l => l.ActionType == query.ActionType);

        if (query.IsSuccess.HasValue)
            q = q.Where(l => l.IsSuccess == query.IsSuccess.Value);

        if (query.From.HasValue)
            q = q.Where(l => l.Timestamp >= query.From.Value);

        if (query.To.HasValue)
            q = q.Where(l => l.Timestamp <= query.To.Value);

        return q;
    }
}
