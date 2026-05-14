using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class PasswordHistoryRepository<TUser> : BaseRepository<PasswordHistory, TUser>, IPasswordHistoryRepository where TUser : BaseAuthUser
{
    public PasswordHistoryRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public new async Task<PasswordHistory> CreateAsync(PasswordHistory history)
    {
        _context.PasswordHistories.Add(history);
        return await Task.FromResult(history);
    }

    public async Task<List<PasswordHistory>> GetRecentByUserIdAsync(Guid userId, int limit)
    {
        return await _context.PasswordHistories
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }
}
