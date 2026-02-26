# AuthPackage.Core — Developer Reference

## Overview

`AuthPackage.Core` is the foundation layer. It contains no runtime dependencies beyond `Microsoft.Extensions.*` — no EF Core, no ASP.NET, no BCrypt. Everything here is a contract (interface, entity, options record) that the rest of the stack implements.

If you are building a custom implementation of any auth layer, this is the **only** project you need to reference.

---

## Entities

### `BaseAuthUser`

The abstract base for all user types. Your custom user class must inherit from this.

```csharp
public class MyUser : ApplicationUser
{
    public string? Department { get; set; }
}
```

| Property | Type | Description |
|---|---|---|
| `Id` | `Guid` | Auto-generated primary key |
| `PasswordHash` | `string` | Stored BCrypt hash. Never exposed in JSON responses (`JsonIgnore`) |
| `CreatedAt` | `DateTime` | UTC timestamp set on creation |
| `IsActive` | `bool` | Default `true`. Login fails if `false` |
| `IsDeleted` | `bool` | Default `false`. Login fails if `true`. Soft-delete pattern |
| `LastLoginAt` | `DateTime?` | Updated on every successful login |
| `FailedLoginAttempts` | `int` | Incremented on failed password check. Reset on success |
| `LockoutEnd` | `DateTime?` | Set when max failed attempts reached |
| `Email` | `string?` | Raw email (original casing) |
| `NormalizedEmail` | `string?` | Uppercased. Used for indexed lookups |
| `UserName` | `string?` | Raw username |
| `NormalizedUserName` | `string?` | Uppercased. Used for indexed lookups |
| `PhoneNumber` | `string?` | Raw phone (e.g. `+994501234567`) |
| `NormalizedPhoneNumber` | `string?` | Stripped to digits + leading `+` |
| `FullName` | `string?` | Display name |
| `EmailConfirmed` | `bool` | Email verification flag |
| `PhoneNumberConfirmed` | `bool` | Phone verification flag |
| `TwoFactorEnabled` | `bool` | 2FA toggle. Logic handled in AuthService |
| `TwoFactorSecret` | `string?` | TOTP secret. `JsonIgnore` — never sent in responses |
| `RefreshTokens` | `ICollection<RefreshToken>` | Navigation. `JsonIgnore` |
| `UserRoles` | `ICollection<UserRole>` | Navigation. `JsonIgnore` |

**Rules:**
- Always use `NormalizedEmail`, `NormalizedUserName`, `NormalizedPhoneNumber` in database queries
- Never read `PasswordHash` or `TwoFactorSecret` in API responses — they are `JsonIgnore`
- `IsDeleted=true` and `IsActive=false` both block login independently

---

### `ApplicationUser`

The concrete default implementation of `BaseAuthUser`. Empty class — ready to use or extend.

```csharp
public class ApplicationUser : BaseAuthUser { }
```

---

### `Role`

Dynamic role entity. Roles are stored in the database and created at runtime — not hardcoded.

| Property | Type | Description |
|---|---|---|
| `Id` | `Guid` | Primary key |
| `Name` | `string` | Display name, e.g. `"Editor"` |
| `NormalizedName` | `string` | Uppercased. Used for unique index lookups |
| `Description` | `string?` | Optional description |
| `IsSystem` | `bool` | System roles (e.g. `SuperAdmin`) cannot be deleted |
| `CreatedAt` | `DateTime` | UTC creation time |
| `RolePermissions` | `ICollection<RolePermission>` | Navigation |
| `UserRoles` | `ICollection<UserRole>` | Navigation |

**Rules:**
- `NormalizedName` must be unique across all roles
- `IsSystem=true` roles (like `SuperAdmin`) should never be deleted through admin UI

---

### `Permission`

A single capability token in `Resource.Action` format.

| Property | Type | Description |
|---|---|---|
| `Id` | `Guid` | Primary key |
| `Name` | `string` | Full permission, e.g. `"Users.Read"` |
| `NormalizedName` | `string` | Uppercased. Unique index |
| `Description` | `string?` | What this permission grants |
| `Resource` | `string?` | Left part of name (e.g. `"Users"`) |
| `Action` | `string?` | Right part of name (e.g. `"Read"`) |
| `CreatedAt` | `DateTime` | UTC creation time |

**Permission naming convention:**
```
{Resource}.{Action}

Users.Read         — view user list
Users.Write        — create / update users
Roles.Read         — view roles
Roles.Create       — create new roles
Roles.Assign       — assign roles to users
Permissions.Read   — view permissions
Permissions.Create — create new permissions
Audit.View         — view audit log
```

---

### `RolePermission`

Composite join table linking `Role` → `Permission`. No surrogate key.

| Property | Type |
|---|---|
| `RoleId` | `Guid` (PK part) |
| `PermissionId` | `Guid` (PK part) |

---

### `UserRole`

Composite join table linking a user → `Role`, with assignment metadata.

| Property | Type | Description |
|---|---|---|
| `UserId` | `Guid` (PK part) | The user |
| `RoleId` | `Guid` (PK part) | The role |
| `AssignedAt` | `DateTime` | When it was assigned |
| `AssignedByUserId` | `Guid?` | Admin who performed the assignment |

---

### `AuditLog`

Immutable record of every security-relevant event.

| Property | Type | Description |
|---|---|---|
| `Id` | `Guid` | Primary key |
| `UserId` | `Guid?` | Null for system-initiated events |
| `ActionType` | `string` | Event type (see table below) |
| `EntityName` | `string?` | Affected entity class, e.g. `"User"` |
| `EntityId` | `string?` | Affected entity ID |
| `IPAddress` | `string?` | Caller IP (IPv4 or IPv6, max 45 chars) |
| `UserAgent` | `string?` | Caller User-Agent header |
| `IsSuccess` | `bool` | Whether the action succeeded |
| `FailureReason` | `string?` | Populated only when `IsSuccess=false` |
| `Timestamp` | `DateTime` | UTC timestamp |

**Canonical ActionType values:**

| ActionType | IsSuccess variants |
|---|---|
| `UserRegistration` | true / false |
| `Login` | true / false |
| `TokenRefresh` | true / false |
| `PasswordChange` | true / false |
| `RoleAssigned` | true |
| `RoleRemoved` | true |
| `RoleCreated` | true |
| `PermissionCreated` | true |
| `PermissionAssignedToRole` | true |
| `PermissionRemovedFromRole` | true |
| `UserActivated` | true |
| `UserDeactivated` | true |
| `UserSoftDeleted` | true |
| `SuperAdminSeed` | true / false |
| `EmergencyAccessUsed` | true / false |

**Rules:**
- Audit records are never updated or deleted
- Passwords and tokens are **never** written to `FailureReason` or any other field
- Use `EntityId` as a string so any ID type (Guid, int, string) can be stored

---

### `RefreshToken`

| Property | Type | Description |
|---|---|---|
| `Id` | `Guid` | Primary key |
| `UserId` | `Guid` | Owner |
| `TokenHash` | `string` | SHA-256 of the raw token |
| `TokenFamily` | `string?` | Family identifier for rotation-reuse detection |
| `ReplacedByToken` | `string?` | Set to `"ROTATED"` on rotation |
| `ExpiresAt` | `DateTime` | UTC expiry |
| `IsRevoked` | `bool` | Set on logout, rotation, or replay detection |
| `RevokedAt` | `DateTime?` | UTC revocation time |
| `IpAddress` | `string?` | IP of the session that created this token |
| `UserAgent` | `string?` | User-Agent of the session |

**Rules:**
- Raw token value is **never stored** — only `TokenHash` (SHA-256)
- When reuse of a revoked token is detected, the entire `TokenFamily` is revoked (all sessions)

---

## Interfaces

### `IAuthService<TUser>`

Core auth operations.

```csharp
Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata);
Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
Task LogoutAsync(string refreshToken);
Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
```

### `IUserRepository<TUser>`

```csharp
Task<TUser?> GetByIdAsync(Guid id);
Task<TUser?> GetByEmailAsync(string normalizedEmail);
Task<TUser?> GetByUsernameAsync(string normalizedUsername);
Task<TUser?> GetByPhoneNumberAsync(string normalizedPhone);
Task<TUser?> GetByIdentifierAsync(string identifier);    // auto-detects type
Task<IEnumerable<TUser>> GetAllAsync(int page, int pageSize, string? search);
Task<int> CountAsync(string? search);
Task<TUser> CreateAsync(TUser user);
Task UpdateAsync(TUser user);
Task<bool> AnyWithRoleAsync(string roleName);
```

### `IRoleRepository`

```csharp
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
```

### `IPermissionRepository`

```csharp
Task<Permission?> GetByIdAsync(Guid id);
Task<Permission?> GetByNameAsync(string normalizedName);
Task<IEnumerable<Permission>> GetAllAsync();
Task<IEnumerable<Permission>> GetByUserIdAsync(Guid userId);
Task<Permission> CreateAsync(Permission permission);
Task DeleteAsync(Guid id);
```

### `IAuditLogRepository`

```csharp
Task CreateAsync(AuditLog log);
Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId);
Task<IEnumerable<AuditLog>> QueryAsync(AuditLogQuery query);
Task<int> CountAsync(AuditLogQuery query);
```

`AuditLogQuery` record:{
  `UserId?`, `ActionType?`, `IsSuccess?`, `From?`, `To?`, `Page`, `PageSize`
}

### `IAuditLogger`

```csharp
Task LogAsync(
    string actionType,
    bool isSuccess,
    string? entityName = null,
    string? entityId = null,
    string? failureReason = null,
    Guid? userId = null,
    string? ipAddress = null,
    string? userAgent = null);
```

**Rules:**
- Never pass a password or token as `failureReason`
- Use canonical `ActionType` values from the table above

### `ITokenGenerator`

```csharp
string GenerateAccessToken(BaseAuthUser user, IEnumerable<string> roles,
    IEnumerable<string> permissions, IEnumerable<Claim>? additionalClaims = null,
    int? overrideExpiryMinutes = null);
string GenerateRefreshToken();
string HashRefreshToken(string token);
```

### `IPasswordHasher`

```csharp
string HashPassword(string password);
bool VerifyPassword(string password, string hash);
```

### `ILockoutPolicy`

```csharp
bool IsLockedOut(BaseAuthUser user);
void RecordFailedAttempt(BaseAuthUser user);
void ResetAttempts(BaseAuthUser user);
```

### `IPermissionResolver`

```csharp
Task<bool> HasPermissionAsync(Guid userId, string permission);
Task<IEnumerable<string>> GetPermissionsAsync(Guid userId);
bool IsSuperAdmin(IEnumerable<string> roles);
```

**Rules:**
- `IsSuperAdmin` must always return `true` for the `SuperAdmin` role regardless of other logic
- `GetPermissionsAsync` must return ALL permissions when called for a SuperAdmin

### `IUserClaimsEnricher`

```csharp
Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user);
```

Called during login and token refresh to inject additional claims into the JWT.

### `IAuthEventHandler`

```csharp
Task OnLoginSuccessAsync(BaseAuthUser user);
Task OnLoginFailureAsync(string identifier, string reason);
Task OnUserCreatedAsync(BaseAuthUser user);
Task OnPasswordChangedAsync(BaseAuthUser user);
Task OnRoleAssignedAsync(BaseAuthUser user, string roleName);
Task OnAccountLockedAsync(BaseAuthUser user);
Task OnEmergencyAccessUsedAsync(string ipAddress);
```

### `IAdminService`

Full CRUD interface for admin operations. See `AuthPackage.AdminAPI` USAGE.md for endpoint-level documentation.

---

## Options

### `AuthPackageOptions`

Root options object. All sub-options can be configured from ENV variables (see `AuthPackage.Web` USAGE.md for the full ENV variable table).

```csharp
public class AuthPackageOptions
{
    public JwtOptions Jwt { get; set; }
    public RefreshTokenOptions RefreshToken { get; set; }
    public LockoutOptions Lockout { get; set; }
    public AuditOptions Audit { get; set; }
    public CookieOptions Cookie { get; set; }
    public RateLimitOptions RateLimit { get; set; }
    public SuperAdminOptions SuperAdmin { get; set; }
    public EmergencyAccessOptions EmergencyAccess { get; set; }
    public DatabaseOptions Database { get; set; }
    public string ProjectId { get; set; }
    public string EnvSecret { get; set; }
}
```

| Sub-option | Key properties |
|---|---|
| `JwtOptions` | `SecretKey`, `Issuer`, `Audience`, `ExpiryMinutes` (default 60) |
| `RefreshTokenOptions` | `ExpiryDays` (default 7), `RotateTokens` (default true) |
| `LockoutOptions` | `MaxFailedAttempts` (default 5), `LockoutMinutes` (default 15) |
| `AuditOptions` | `EnableAuditLogging` (default true) |
| `CookieOptions` | `UseCookies`, `CookieName`, `HttpOnly`, `Secure`, `SameSite` (default Strict) |
| `RateLimitOptions` | `EnableRateLimiting`, `PermitLimit`, `WindowSeconds`, `QueueLimit` |
| `SuperAdminOptions` | `Username`, `Email`, `Phone`, `Password`, `CreateIfNotExists` |
| `EmergencyAccessOptions` | `Enabled`, `Key`, `TokenExpiryMinutes` (default 5) |
| `DatabaseOptions` | `Provider` (`postgres`/`mssql`), `ConnectionString` |

**Rules:**
- `SuperAdminOptions.Password` is a plain text password set via ENV. It is hashed immediately in the Seeder and the reference is nulled. It is never written to any log.
- `EmergencyAccessOptions.Key` must be treated as a secret. Rotate it if leaked.
- `ProjectId` is embedded as a `project_id` claim in every JWT. Admin UI can validate it.
