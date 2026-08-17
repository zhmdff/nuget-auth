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
        await _dbSet
            .Where(t => t.Id == id && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow));
    }

    public async Task RevokeAllForUserAsync(Guid userId)
    {
        await _dbSet
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, DateTime.UtcNow));
    }
}
