using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class DeviceTrustTokenRepository<TUser> : BaseRepository<DeviceTrustToken, TUser>, IDeviceTrustTokenRepository where TUser : BaseAuthUser
{
    public DeviceTrustTokenRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public async Task<DeviceTrustToken?> GetByHashAsync(string tokenHash)
    {
        return await _dbSet.FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
    }

    public async Task RevokeAsync(Guid id)
    {
#if NET7_0_OR_GREATER
        await _dbSet
            .Where(t => t.Id == id && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow));
#else
        // EF Core 6 has no ExecuteUpdateAsync: load, mutate, save. Unlike the bulk update this also
        // flushes any other pending tracked changes on the context.
        var now = DateTime.UtcNow;
        var rows = await _dbSet
            .Where(t => t.Id == id && !t.IsRevoked)
            .ToListAsync();
        foreach (var t in rows)
        {
            t.IsRevoked = true;
            t.RevokedAt = now;
        }
        await _context.SaveChangesAsync();
#endif
    }

    public Task<int> DeleteExpiredChunkedAsync(DateTime before, int chunkSize) =>
        DeleteChunkAsync(_dbSet.Where(t => t.ExpiresAt < before || (t.IsRevoked && t.RevokedAt < before)).OrderBy(t => t.ExpiresAt), chunkSize);

    public async Task RevokeAllForUserAsync(Guid userId)
    {
#if NET7_0_OR_GREATER
        await _dbSet
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow));
#else
        // EF Core 6 has no ExecuteUpdateAsync: load, mutate, save. Unlike the bulk update this also
        // flushes any other pending tracked changes on the context.
        var now = DateTime.UtcNow;
        var rows = await _dbSet
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ToListAsync();
        foreach (var t in rows)
        {
            t.IsRevoked = true;
            t.RevokedAt = now;
        }
        await _context.SaveChangesAsync();
#endif
    }
}
