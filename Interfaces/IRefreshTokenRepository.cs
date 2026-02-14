using AuthPackage.Entities;

namespace AuthPackage.Interfaces
{
    public interface IRefreshTokenRepository<TUser> where TUser : BaseUser
    {
        Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash);
        Task<RefreshToken?> ValidateRefreshTokenAsync(string token);
        Task SaveRefreshTokenAsync(int userId, string token, DateTime expiresAt, string? tokenFamily = null, string? replacedByToken = null, string? ipAddress = null, string? userAgent = null);
        Task RevokeRefreshTokenAsync(string token);
        Task RevokeTokenFamilyAsync(string tokenFamily);
        Task<int> DeleteExpiredTokensAsync();
    }
}
