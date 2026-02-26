using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthPackage.Infrastructure.Repositories;

public class RefreshTokenRepository<TUser> : IRefreshTokenRepository where TUser : BaseAuthUser
{
    private readonly AuthDbContext<TUser> _context;

    public RefreshTokenRepository(AuthDbContext<TUser> context)
    {
        _context = context;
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

    public async Task CreateAsync(RefreshToken token)
    {
        _context.RefreshTokens.Add(token);
    }

    public async Task UpdateAsync(RefreshToken token)
    {
        _context.RefreshTokens.Update(token);
    }

    public async Task RevokeFamilyAsync(string tokenFamily)
    {
        var tokens = await _context.RefreshTokens
            .Where(t => t.TokenFamily == tokenFamily && !t.IsRevoked)
            .ToListAsync();

        foreach (var token in tokens)
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
        }
    }

    public async Task DeleteExpiredAsync(DateTime before)
    {
        var expired = await _context.RefreshTokens
            .Where(t => t.ExpiresAt < before || t.IsRevoked)
            .ToListAsync();

        _context.RefreshTokens.RemoveRange(expired);
    }
}
