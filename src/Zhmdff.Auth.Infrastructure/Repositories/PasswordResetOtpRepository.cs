using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class PasswordResetOtpRepository<TUser> : BaseRepository<PasswordResetOtp, TUser>, IPasswordResetOtpRepository
    where TUser : BaseAuthUser
{
    public PasswordResetOtpRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public async Task<PasswordResetOtp?> GetLatestValidByUserIdAsync(Guid userId, OtpPurpose purpose)
    {
        return await _context.PasswordResetOtps
            .Where(o => o.UserId == userId && o.Purpose == purpose && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public async Task InvalidateAllForUserAsync(Guid userId, OtpPurpose purpose)
    {
        var otps = await _context.PasswordResetOtps
            .Where(o => o.UserId == userId && o.Purpose == purpose && !o.IsUsed)
            .ToListAsync();

        foreach (var otp in otps)
            otp.IsUsed = true;
    }

    public Task<bool> TryUseAttemptAsync(Guid id, int maxAttempts) => ChangeAttemptCountAsync(id, 1, maxAttempts);

    public Task ReleaseAttemptAsync(Guid id) => ChangeAttemptCountAsync(id, -1, int.MaxValue);

    private async Task<bool> ChangeAttemptCountAsync(Guid id, int change, int maxAttempts)
    {
#if NET7_0_OR_GREATER
        return await _context.PasswordResetOtps
            .Where(o => o.Id == id && !o.IsUsed && o.AttemptCount < maxAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.AttemptCount, o => o.AttemptCount + change)) == 1;
#else
        // EF Core 6 has no ExecuteUpdateAsync. AttemptCount is a concurrency token there (see AuthDbContext),
        // so a parallel request makes the save fail instead of losing a count; reload and try again.
        var otp = await _context.PasswordResetOtps.FirstOrDefaultAsync(o => o.Id == id);
        while (otp != null && !otp.IsUsed && otp.AttemptCount < maxAttempts)
        {
            otp.AttemptCount += change;
            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                await _context.Entry(otp).ReloadAsync();
            }
        }
        return false;
#endif
    }

    public Task<int> CountCreatedSinceAsync(Guid userId, OtpPurpose purpose, DateTime since) =>
        _context.PasswordResetOtps.CountAsync(o => o.UserId == userId && o.Purpose == purpose && o.CreatedAt > since);

    public async Task DeleteExpiredAsync(DateTime before)
    {
        var expired = await _context.PasswordResetOtps
            .Where(o => o.ExpiresAt <= before)
            .ToListAsync();

        _context.PasswordResetOtps.RemoveRange(expired);
    }
}
