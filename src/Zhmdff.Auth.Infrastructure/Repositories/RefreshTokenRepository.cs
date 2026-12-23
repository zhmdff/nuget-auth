using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class RefreshTokenRepository<TUser> : BaseRepository<RefreshToken, TUser>, IRefreshTokenRepository where TUser : BaseAuthUser
{
    public RefreshTokenRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public async Task<RefreshToken?> GetByHashAsync(string tokenHash)
    {
        return await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
    }

    public async Task<IEnumerable<RefreshToken>> GetActiveTokensByFamilyAsync(string tokenFamily)
    {
        return await _context.RefreshTokens
            .Where(t => t.TokenFamily == tokenFamily && !t.IsRevoked && t.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();
    }

    public async Task RevokeFamilyAsync(string tokenFamily)
    {
#if NET7_0_OR_GREATER
        await _context.RefreshTokens
            .Where(t => t.TokenFamily == tokenFamily && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow));
#else
        // EF Core 6 has no ExecuteUpdateAsync: load, mutate, save. Unlike the bulk update this also
        // flushes any other pending tracked changes on the context.
        var now = DateTime.UtcNow;
        var rows = await _context.RefreshTokens
            .Where(t => t.TokenFamily == tokenFamily && !t.IsRevoked)
            .ToListAsync();
        foreach (var t in rows)
        {
            t.IsRevoked = true;
            t.RevokedAt = now;
        }
        await _context.SaveChangesAsync();
#endif
    }

    public async Task RevokeAllForUserAsync(Guid userId, string reason)
    {
#if NET7_0_OR_GREATER
        await _context.RefreshTokens
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow)
                .SetProperty(t => t.ReplacedByToken, reason));
#else
        // EF Core 6 has no ExecuteUpdateAsync: load, mutate, save. Unlike the bulk update this also
        // flushes any other pending tracked changes on the context.
        var now = DateTime.UtcNow;
        var rows = await _context.RefreshTokens
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ToListAsync();
        foreach (var t in rows)
        {
            t.IsRevoked = true;
            t.RevokedAt = now;
            t.ReplacedByToken = reason;
        }
        await _context.SaveChangesAsync();
#endif
    }

    public async Task DeleteExpiredAsync(DateTime before)
    {
        var expired = await _context.RefreshTokens
            .Where(t => t.ExpiresAt < before || (t.IsRevoked && t.RevokedAt < before))
            .ToListAsync();

        _context.RefreshTokens.RemoveRange(expired);
    }

    public Task<int> DeleteExpiredChunkedAsync(DateTime before, int chunkSize) =>
        DeleteChunkAsync(_dbSet.Where(t => t.ExpiresAt < before || (t.IsRevoked && t.RevokedAt < before)).OrderBy(t => t.ExpiresAt), chunkSize);
}
