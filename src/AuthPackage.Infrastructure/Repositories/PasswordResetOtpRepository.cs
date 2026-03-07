using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthPackage.Infrastructure.Repositories;

public class PasswordResetOtpRepository<TUser> : IPasswordResetOtpRepository
    where TUser : BaseAuthUser
{
    private readonly AuthDbContext<TUser> _context;

    public PasswordResetOtpRepository(AuthDbContext<TUser> context)
    {
        _context = context;
    }

    public async Task CreateAsync(PasswordResetOtp otp)
    {
        _context.PasswordResetOtps.Add(otp);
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
