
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
    /// <summary>Returns the lockout duration for a given failed-attempt count. Default: 15 min flat.</summary>
    TimeSpan GetLockoutDuration(int failedAttemptCount) => TimeSpan.FromMinutes(15);
}

public interface IAuditLogger
{
    /// <summary>
    /// Persists a security audit record to the database.
    /// </summary>
    /// <param name="actionType">Normalized action name, e.g. "Login", "PasswordChange", "RoleAssigned".</param>
    /// <param name="isSuccess">Whether the action succeeded.</param>
    /// <param name="entityName">Name of the affected entity type, e.g. "User", "Role".</param>
    /// <param name="entityId">ID of the affected entity.</param>
    /// <param name="failureReason">Internal failure reason — never expose raw values to end-users.</param>
    /// <param name="userId">The authenticated actor performing the action. Null for unauthenticated attempts.</param>
    /// <param name="ipAddress">Client IP address from request metadata.</param>
    /// <param name="userAgent">Client User-Agent from request metadata.</param>
    /// <param name="identifier">
    /// Raw login identifier (email / username / phone) supplied by the caller.
    /// Captured even on failed attempts where <paramref name="userId"/> cannot be resolved.
    /// </param>
    /// <param name="details">
    /// Extra contextual key-value pairs serialized to JSON and stored in <c>AuditLog.AdditionalData</c>.
    /// Examples: role name on assignment, changed fields on profile update, social provider name.
    /// </param>
    Task LogAsync(
        string actionType,
        bool isSuccess,
        string? entityName = null,
        string? entityId = null,
        string? failureReason = null,
        Guid? userId = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? identifier = null,
        Dictionary<string, string?>? details = null,
        bool saveChanges = true);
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
    /// <summary>
    /// Called after a user deleted their account, to delete your own data about them. Only the Id is left on <paramref name="user"/>.
    /// The deletion cannot be undone at this point, so an exception is logged and does not reach the caller.
    /// </summary>
    Task OnUserDeletedAsync(BaseAuthUser user) => Task.CompletedTask;
}

public interface IPermissionResolver
{
    Task<bool> HasPermissionAsync(Guid userId, string permission);
    Task<IEnumerable<string>> GetPermissionsAsync(Guid userId);
    bool IsSuperAdmin(IEnumerable<string> roles);
    bool IsSuperAdmin(BaseAuthUser user);
    Task<bool> IsSuperAdminAsync(BaseAuthUser user);
}

public interface IUserClaimsEnricher
{
    Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user);
}

public interface IOAuthProvider
{
    string ProviderName { get; }
    string GetAuthorizationUrl(string state);
    Task<SocialUserInfo> ExchangeCodeAsync(string code);
}

/// <summary>Checks the ID tokens that Google's and Apple's own login windows give to a phone app.</summary>
public interface ISocialTokenVerifier
{
    /// <summary>Null when the token is not valid for this app.</summary>
    Task<SocialUserInfo?> VerifyGoogleAsync(string? idToken);
    /// <summary>A one-time value that the app passes to Apple and that Apple puts in the ID token.</summary>
    Task<string> CreateNonceAsync();
    /// <summary>Null when the token, nonce or authorization code is not valid. Uses up the nonce and the code.</summary>
    Task<SocialUserInfo?> VerifyAppleAsync(AppleTokenRequest request);
}

public interface IRegistrationPolicy<TUser> where TUser : BaseAuthUser
{
    Task<Result> ValidateRegistrationAsync(RegisterRequest request, ClaimsPrincipal? caller = null);
}

public class SocialUserInfo
{
    public string Provider { get; set; } = string.Empty;
    public string ProviderUserId { get; set; } = string.Empty;
    public string? Email { get; set; }
    /// <summary>True only when the provider itself confirmed that this user owns the email today.</summary>
    public bool EmailVerified { get; set; }
    public string? FullName { get; set; }
    /// <summary>Encrypted refresh token to keep with the account. See <see cref="UserSocialAccount.ProviderRefreshToken"/>.</summary>
    public string? ProtectedRefreshToken { get; set; }
    public string? ClientId { get; set; }
}

public interface IAdminService
{
    // Users
    Task<Result<PagedResult<UserDto>>> GetUsersAsync(ClaimsPrincipal caller, int page, int pageSize, string? search);
    Task<Result> SetUserStatusAsync(ClaimsPrincipal caller, Guid userId, bool isActive, Guid performedByUserId);
    Task<Result> SoftDeleteUserAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId);
    /// <summary>For a user who lost their phone. Check who is asking first, because the password is then enough to log in.</summary>
    Task<Result> DisableTwoFactorAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId);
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
    Task<Result<PagedResult<AuditLog>>> GetAuditLogsAsync(ClaimsPrincipal caller, AuditLogQuery query);
}

public class PagedResult<T>
{
    public IEnumerable<T> Items { get; set; } = Enumerable.Empty<T>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }

    public PagedResult() { }
    public PagedResult(IEnumerable<T> items, int totalCount, int page, int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        Page = page;
        PageSize = pageSize;
    }
}

public class Result
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }

    public Result() { }
    public Result(bool success, string? errorMessage = null)
    {
        Success = success;
        ErrorMessage = errorMessage;
    }

    public static Result Succeeded() => new(true);
    public static Result Failure(string error) => new(false, error);
    public static T FromValidation<T>(Dictionary<string, string[]> errors) where T : Result, new()
    {
        return new T
        {
            Success = false,
            ErrorMessage = string.Join(", ", errors.Values.SelectMany(v => v))
        };
    }
}

public class Result<T> : Result
{
    public T? Data { get; set; }

    public Result() { }
    public Result(bool success, T? data = default, string? errorMessage = null) : base(success, errorMessage)
    {
        Data = data;
    }

    public static Result<T> Succeeded(T data) => new(true, data);
    public static new Result<T> Failure(string error) => new(false, default, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RoleAction
{
    Assign,
    Remove
}

/// <summary>
/// Allows consumers to modify the JWT claim set before token signing.
/// Register a custom implementation via services.AddScoped&lt;IClaimsTransformer, MyTransformer&gt;()
/// BEFORE calling AddAuthPackage — TryAddScoped will not override it.
/// </summary>
public interface IClaimsTransformer
{
    /// <summary>
    /// Called with the assembled base claims (sub, jti, email, name, roles, permissions, extra).
    /// Return the final claim list to embed in the JWT.
    /// </summary>
    IEnumerable<Claim> Transform(BaseAuthUser user, List<Claim> baseClaims);
}
