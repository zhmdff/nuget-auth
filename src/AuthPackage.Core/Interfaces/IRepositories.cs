using AuthPackage.Core.Entities;

namespace AuthPackage.Core.Interfaces;

public interface IUserRepository<TUser> where TUser : BaseAuthUser
{
    Task<TUser?> GetByIdAsync(int id);
    Task<TUser?> GetByEmailAsync(string email);
    Task<TUser?> GetByUsernameAsync(string username);
    Task<TUser?> GetByPhoneNumberAsync(string phoneNumber);
    Task<TUser?> GetByIdentifierAsync(string identifier);
    Task<TUser> CreateAsync(TUser user);
    Task UpdateAsync(TUser user);
    Task DeleteAsync(int id);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash);
    Task<IEnumerable<RefreshToken>> GetActiveTokensByFamilyAsync(string tokenFamily);
    Task CreateAsync(RefreshToken token);
    Task UpdateAsync(RefreshToken token);
    Task RevokeFamilyAsync(string tokenFamily);
    Task DeleteExpiredAsync(DateTime before);
}

public interface IAuditLogRepository
{
    Task CreateAsync(AuditLog log);
    Task<IEnumerable<AuditLog>> GetByUserIdAsync(int userId);
}
