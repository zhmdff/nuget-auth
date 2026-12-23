

namespace Zhmdff.Auth;

public interface IUserRepository<TUser> where TUser : BaseAuthUser
{
    Task<TUser?> GetByIdAsync(Guid id);
    /// <summary>The user row alone (one query, identity-map aware) — no UserRoles/Role graph. Use when roles are read separately.</summary>
    Task<TUser?> FindByIdAsync(Guid id);
    /// <summary>Like the two methods below, skips deleted users: their email, username and phone can be used again.</summary>
    Task<TUser?> GetByEmailAsync(string normalizedEmail);
    Task<TUser?> GetByUsernameAsync(string normalizedUsername);
    Task<TUser?> GetByPhoneNumberAsync(string normalizedPhone);
    Task<TUser?> GetByIdentifierAsync(string identifier);
    Task<PagedResult<TUser>> GetAllAsync(int page = 1, int pageSize = 20, string? search = null);
    Task<TUser> CreateAsync(TUser user);
    Task UpdateAsync(TUser user);
    Task<bool> AnyWithRoleAsync(string roleName);
    /// <summary>False when the user does not exist, is deleted or is deactivated. Called for every request with an access token.</summary>
    Task<bool> IsActiveAsync(Guid id);
    Task<TUser?> GetBySocialProviderAsync(string provider, string providerUserId);
    Task LoadSocialAccountsAsync(TUser user);
    /// <summary>
    /// Deletes everything that belongs to the user, clears personal data on the user row and in audit logs, and marks the
    /// row as deleted. Must run in a transaction; the caller saves.
    /// </summary>
    Task EraseAsync(TUser user);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash);
    Task<IEnumerable<RefreshToken>> GetActiveTokensByFamilyAsync(string tokenFamily);
    Task<RefreshToken> CreateAsync(RefreshToken token);
    Task UpdateAsync(RefreshToken token);
    Task RevokeFamilyAsync(string tokenFamily);
    Task RevokeAllForUserAsync(Guid userId, string reason);
    /// <summary>
    /// Deletes tokens that expired or were revoked before the given time. Tokens revoked later must stay,
    /// because seeing one again means that it was stolen.
    /// </summary>
    Task DeleteExpiredAsync(DateTime before);
    /// <inheritdoc cref="DeleteExpiredAsync"/>
    Task<int> DeleteExpiredChunkedAsync(DateTime before, int chunkSize);
}

public interface IDeviceTrustTokenRepository
{
    Task<DeviceTrustToken?> GetByHashAsync(string tokenHash);
    Task<DeviceTrustToken> CreateAsync(DeviceTrustToken token);
    Task RevokeAsync(Guid id);
    Task RevokeAllForUserAsync(Guid userId);
    /// <summary>Deletes up to <paramref name="chunkSize"/> tokens that expired or were revoked before the given time, and returns how many.</summary>
    Task<int> DeleteExpiredChunkedAsync(DateTime before, int chunkSize);
}

public interface IAuditLogRepository
{
    Task<AuditLog> CreateAsync(AuditLog log);
    Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId);
    Task<PagedResult<AuditLog>> QueryAsync(AuditLogQuery query);
    /// <summary>Deletes up to <paramref name="chunkSize"/> entries written before the given time, and returns how many.</summary>
    Task<int> DeleteOlderThanAsync(DateTime before, int chunkSize);
    Task SaveChangesAsync();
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
    Task<PasswordResetOtp> CreateAsync(PasswordResetOtp otp);
    /// <summary>Returns the most recent non-expired, non-used OTP of a user for this purpose. Must never return one made for another purpose.</summary>
    Task<PasswordResetOtp?> GetLatestValidByUserIdAsync(Guid userId, OtpPurpose purpose);
    /// <summary>Marks all existing OTPs of a user for this purpose as used (called before issuing a new one).</summary>
    Task InvalidateAllForUserAsync(Guid userId, OtpPurpose purpose);
    /// <summary>
    /// Atomically counts one check against the OTP, before the code is compared. False when the OTP is used or
    /// out of attempts; the code must then not be compared at all.
    /// </summary>
    Task<bool> TryUseAttemptAsync(Guid id, int maxAttempts);
    /// <summary>Gives back an attempt taken by <see cref="TryUseAttemptAsync"/> after the code turned out correct.</summary>
    Task ReleaseAttemptAsync(Guid id);
    /// <summary>Number of OTPs created for a user and purpose since the given time, used or not.</summary>
    Task<int> CountCreatedSinceAsync(Guid userId, OtpPurpose purpose, DateTime since);
    Task DeleteExpiredAsync(DateTime before);
}

public interface IPasswordHistoryRepository
{
    Task<PasswordHistory> CreateAsync(PasswordHistory history);
    Task<List<PasswordHistory>> GetRecentByUserIdAsync(Guid userId, int limit);
}

public interface IUnitOfWork<TUser> where TUser : BaseAuthUser
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, Func<Exception, string>? errorFormatter = null) where T : Result, new();
}

public record AuditLogQuery(
    Guid? UserId = null,
    string? ActionType = null,
    string? EntityName = null,
    string? EntityId = null,
    string? IPAddress = null,
    string? Identifier = null,
    bool? IsSuccess = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 50);

