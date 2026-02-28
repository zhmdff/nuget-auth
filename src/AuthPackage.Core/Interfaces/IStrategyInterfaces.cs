using AuthPackage.Core.DTOs;
using AuthPackage.Core.Entities;
using System.Security.Claims;
using System.Text.Json.Serialization;

namespace AuthPackage.Core.Interfaces;

public interface ITokenGenerator
{
    string GenerateAccessToken(BaseAuthUser user, IEnumerable<string> roles, IEnumerable<string> permissions, IEnumerable<Claim>? additionalClaims = null, int? overrideExpiryMinutes = null);
    string GenerateRefreshToken();
    string HashRefreshToken(string token);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}

public interface ILockoutPolicy
{
    bool IsLockedOut(BaseAuthUser user);
    void RecordFailedAttempt(BaseAuthUser user);
    void ResetAttempts(BaseAuthUser user);
}

public interface IAuditLogger
{
    Task LogAsync(
        string actionType,
        bool isSuccess,
        string? entityName = null,
        string? entityId = null,
        string? failureReason = null,
        Guid? userId = null,
        string? ipAddress = null,
        string? userAgent = null);
}

public interface IAuthEventHandler
{
    Task OnLoginSuccessAsync(BaseAuthUser user);
    Task OnLoginFailureAsync(string identifier, string reason);
    Task OnUserCreatedAsync(BaseAuthUser user);
    Task OnPasswordChangedAsync(BaseAuthUser user);
    Task OnRoleAssignedAsync(BaseAuthUser user, string roleName);
    Task OnAccountLockedAsync(BaseAuthUser user);
    Task OnEmergencyAccessUsedAsync(string ipAddress);
}

public interface IPermissionResolver
{
    Task<bool> HasPermissionAsync(Guid userId, string permission);
    Task<IEnumerable<string>> GetPermissionsAsync(Guid userId);
    bool IsSuperAdmin(IEnumerable<string> roles);
}

public interface IUserClaimsEnricher
{
    Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user);
}

public interface IAdminService
{
    // Users
    Task<AdminUserListResult> GetUsersAsync(int page, int pageSize, string? search);
    Task<bool> SetUserStatusAsync(Guid userId, bool isActive, Guid performedByUserId);
    Task<bool> SoftDeleteUserAsync(Guid userId, Guid performedByUserId);
    Task<bool> AssignRoleToUserAsync(Guid userId, Guid roleId, Guid performedByUserId);
    Task<bool> RemoveRoleFromUserAsync(Guid userId, Guid roleId, Guid performedByUserId);

    // Roles
    Task<IEnumerable<Role>> GetRolesAsync();
    Task<Role> CreateRoleAsync(string name, string? description, Guid performedByUserId);
    Task<bool> AssignPermissionToRoleAsync(Guid roleId, Guid permissionId, Guid performedByUserId);
    Task<bool> RemovePermissionFromRoleAsync(Guid roleId, Guid permissionId, Guid performedByUserId);

    // Permissions
    Task<IEnumerable<Permission>> GetPermissionsAsync();
    Task<Permission> CreatePermissionAsync(string name, string? description, Guid performedByUserId);

    // Audit
    Task<AuditLogQueryResult> GetAuditLogsAsync(AuditLogQuery query);
}

public record AdminUserListResult(IEnumerable<UserDto> Users, int Total, int Page, int PageSize);
public record AuditLogQueryResult(IEnumerable<AuditLog> Logs, int Total, int Page, int PageSize);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RoleAction
{
    Assign,
    Remove
}
