using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class PasswordResetOtpRepository<TUser> : BaseRepository<PasswordResetOtp, TUser>, IPasswordResetOtpRepository
    where TUser : BaseAuthUser
{
    public PasswordResetOtpRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public async Task<PasswordResetOtp?> GetLatestValidByUserIdAsync(Guid userId)
    {
        return await _context.PasswordResetOtps
            .Where(o => o.UserId == userId && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public async Task InvalidateAllForUserAsync(Guid userId)
    {
        var otps = await _context.PasswordResetOtps
            .Where(o => o.UserId == userId && !o.IsUsed)
            .ToListAsync();

        foreach (var otp in otps)
            otp.IsUsed = true;
    }

    public async Task DeleteExpiredAsync(DateTime before)
    {
        var expired = await _context.PasswordResetOtps
            .Where(o => o.ExpiresAt <= before)
            .ToListAsync();

        _context.PasswordResetOtps.RemoveRange(expired);
    }
}
