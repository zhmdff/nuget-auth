using AuthPackage.Core.Entities;

namespace AuthPackage.Core.Interfaces;

public interface IUserRepository<TUser> where TUser : BaseAuthUser
{
    Task<TUser?> GetByIdAsync(Guid id);
    Task<TUser?> GetByEmailAsync(string normalizedEmail);
    Task<TUser?> GetByUsernameAsync(string normalizedUsername);
    Task<TUser?> GetByPhoneNumberAsync(string normalizedPhone);
    Task<TUser?> GetByIdentifierAsync(string identifier);
    Task<IEnumerable<TUser>> GetAllAsync(int page = 1, int pageSize = 20, string? search = null);
    Task<int> CountAsync(string? search = null);
    Task<TUser> CreateAsync(TUser user);
    Task UpdateAsync(TUser user);
    Task<bool> AnyWithRoleAsync(string roleName);
    Task<TUser?> GetBySocialProviderAsync(string provider, string providerUserId);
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
    Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<AuditLog>> QueryAsync(AuditLogQuery query);
    Task<int> CountAsync(AuditLogQuery query);
}

public interface IRoleRepository
{
    Task<Role?> GetByIdAsync(Guid id);
    Task<Role?> GetByNameAsync(string normalizedName);
    Task<IEnumerable<Role>> GetAllAsync();
    Task<IEnumerable<string>> GetPermissionsForRoleAsync(Guid roleId);
    Task<IEnumerable<string>> GetRoleNamesByUserIdAsync(Guid userId);
    Task<Role> CreateAsync(Role role);
    Task UpdateAsync(Role role);
    Task AssignPermissionAsync(Guid roleId, Guid permissionId);
    Task RemovePermissionAsync(Guid roleId, Guid permissionId);
    Task AssignRoleToUserAsync(Guid userId, Guid roleId, Guid? assignedByUserId = null);
    Task RemoveRoleFromUserAsync(Guid userId, Guid roleId);
}

public interface IPermissionRepository
{
    Task<Permission?> GetByIdAsync(Guid id);
    Task<Permission?> GetByNameAsync(string normalizedName);
    Task<IEnumerable<Permission>> GetAllAsync();
    Task<IEnumerable<Permission>> GetByUserIdAsync(Guid userId);
    Task<Permission> CreateAsync(Permission permission);
    Task DeleteAsync(Guid id);
}

public interface IPasswordResetOtpRepository
{
    Task CreateAsync(PasswordResetOtp otp);
    /// <summary>Returns the most recent non-expired, non-used OTP for a user.</summary>
    Task<PasswordResetOtp?> GetLatestValidByUserIdAsync(Guid userId);
    /// <summary>Marks all existing OTPs for a user as used (called before issuing a new one).</summary>
    Task InvalidateAllForUserAsync(Guid userId);
    Task DeleteExpiredAsync(DateTime before);
}

public record AuditLogQuery(
    Guid? UserId = null,
    string? ActionType = null,
    bool? IsSuccess = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 50);
