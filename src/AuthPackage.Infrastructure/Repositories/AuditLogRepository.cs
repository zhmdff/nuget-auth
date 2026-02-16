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
    }

    public async Task<IEnumerable<AuditLog>> GetByUserIdAsync(int userId)
    {
        return await _context.AuditLogs
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.Timestamp)
            .ToListAsync();
    }
}
