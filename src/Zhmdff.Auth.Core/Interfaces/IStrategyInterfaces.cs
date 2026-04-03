

using System.Security.Claims;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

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

public interface I0AuthProvider
{
    string ProviderName { get; }
    string GetAuthorizationUrl(string state);
    Task<SocialUserInfo> ExchangeCodeAsync(string code);
}

public class SocialUserInfo
{
    public string Provider { get; set; } = string.Empty;
    public string ProviderUserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? FullName { get; set; }
}

public interface IAdminService
{
    // Users
    Task<Result<AdminUserListResult>> GetUsersAsync(ClaimsPrincipal caller, int page, int pageSize, string? search);
    Task<Result> SetUserStatusAsync(ClaimsPrincipal caller, Guid userId, bool isActive, Guid performedByUserId);
    Task<Result> SoftDeleteUserAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId);
    Task<Result> AssignRoleToUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId);
    Task<Result> RemoveRoleFromUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId);

    // Roles
    Task<Result<IEnumerable<Role>>> GetRolesAsync(ClaimsPrincipal caller);
    Task<Result<Role>> CreateRoleAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId);
    Task<Result> AssignPermissionToRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId);
    Task<Result> RemovePermissionFromRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId);

    // Permissions
    Task<Result<IEnumerable<Permission>>> GetPermissionsAsync(ClaimsPrincipal caller);
    Task<Result<Permission>> CreatePermissionAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId);

    // Audit
    Task<Result<AuditLogQueryResult>> GetAuditLogsAsync(ClaimsPrincipal caller, AuditLogQuery query);
}

public record AdminUserListResult(IEnumerable<UserDto> Users, int Total, int Page, int PageSize);
public record AuditLogQueryResult(IEnumerable<AuditLog> Logs, int Total, int Page, int PageSize);

public record Result(bool Succeeded, string? Error = null)
{
    public static Result Success() => new(true);
    public static Result Failure(string error) => new(false, error);
}

public record Result<T>(bool Succeeded, T? Data = default, string? Error = null) : Result(Succeeded, Error)
{
    public static Result<T> Success(T data) => new(true, data);
    public static new Result<T> Failure(string error) => new(false, default, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RoleAction
{
    Assign,
    Remove
}
