# AuthPackage.Infrastructure — Developer Reference

## Overview

`AuthPackage.Infrastructure` is the implementation layer. It provides:

- **EF Core DbContext** with multi-provider support (PostgreSQL / MSSQL)
- **Concrete repositories** for all entities
- **Default service implementations** (AuthService, AdminService, token/password/lockout strategies)
- **Start-up ENV validator** that fails the application fast if required config is missing

This project references `AuthPackage.Core` but not `AuthPackage.Web`. It has no knowledge of HTTP endpoints or middleware.

---

## Database Context

### `AuthDbContext<TUser>`

The central EF Core context. Generic on `TUser` so it works with `ApplicationUser` or any custom extension.

```csharp
// In a consumer project, the context is registered automatically
// by AddAuthPackage<TUser>(). You normally do not register it manually.
services.AddDbContext<AuthDbContext<MyUser>>(options =>
    options.UseNpgsql(connectionString));
```

**DbSets:**

| DbSet | Entity | Notes |
|---|---|---|
| `Users` | `TUser` | Polymorphic — resolves to your concrete user type |
| `RefreshTokens` | `RefreshToken` | Token rotation + revocation table |
| `AuditLogs` | `AuditLog` | Immutable event log |
| `Roles` | `Role` | Dynamic role registry |
| `Permissions` | `Permission` | Dynamic permission registry |
| `RolePermissions` | `RolePermission` | M:M role ↔ permission |
| `UserRoles` | `UserRole` | M:M user ↔ role |

**Indexes created (provider-agnostic):**

| Table | Column | Type |
|---|---|---|
| Users | `NormalizedEmail` | Unique |
| Users | `NormalizedUserName` | Unique |
| Users | `NormalizedPhoneNumber` | Unique |
| Users | `IsDeleted` | Non-unique |
| Users | `IsActive` | Non-unique |
| RefreshTokens | `TokenHash` | Unique |
| RefreshTokens | `TokenFamily` | Non-unique |
| AuditLogs | `Timestamp` | Non-unique |
| AuditLogs | `UserId` | Non-unique |
| AuditLogs | `ActionType` | Non-unique |
| Roles | `NormalizedName` | Unique |
| Permissions | `NormalizedName` | Unique |

**Rules:**
- Never use raw SQL against the `Users` table — always go through the repository
- AuditLogs should be considered append-only from application code
- The context uses cascade-delete: deleting a user cascades RefreshTokens and UserRoles

---

## Database Provider Selection

Provider is chosen at startup from `AUTH_DB_PROVIDER`:

```
AUTH_DB_PROVIDER=postgres   → UseNpgsql()
AUTH_DB_PROVIDER=mssql      → UseSqlServer()
```

No code change is required when switching providers. The null-filter index syntax differences between providers are handled by using provider-agnostic index configuration (no `.HasFilter()` calls).

---

## Repositories

### `UserRepository<TUser>`

Implements `IUserRepository<TUser>`.

**Identifier resolution logic** in `GetByIdentifierAsync(string identifier)`:

```
Input contains '@'          → email path   → GetByEmailAsync(normalized)
Input is all digits (+/-)   → phone path   → GetByPhoneNumberAsync(normalized)
Otherwise                   → username path → GetByUsernameAsync(normalized)
```

Normalization rules:
- Email → `.Trim().ToUpperInvariant()`
- Username → `.Trim().ToUpperInvariant()`
- Phone → strip all non-digit chars except leading `+`

**Pagination in `GetAllAsync`:**
- Automatically excludes soft-deleted users (`IsDeleted=false`)
- Search matches against `NormalizedEmail`, `NormalizedUserName`, and `FullName` (uppercased)
- Orders by `CreatedAt DESC`

**`AnyWithRoleAsync(roleName)`** — used by the Seeder to check whether a SuperAdmin already exists before seeding.

---

### `RefreshTokenRepository<TUser>`

Implements `IRefreshTokenRepository`.

Key behavior: `RevokeFamilyAsync(tokenFamily)` — sets `IsRevoked=true` and `RevokedAt=UTC.Now` on every token in the family. Used both on logout and on replay-attack detection.

`DeleteExpiredAsync(DateTime before)` — removes all tokens where `ExpiresAt < before` OR `IsRevoked=true`. Intended for periodic background cleanup.

---

### `AuditLogRepository<TUser>`

Implements `IAuditLogRepository`.

`QueryAsync(AuditLogQuery)` supports filtering by:
- `UserId` — exact match
- `ActionType` — exact string match
- `IsSuccess` — boolean filter
- `From` / `To` — inclusive timestamp range
- `Page` / `PageSize` — pagination

Results are ordered `Timestamp DESC`.

Each call to `CreateAsync` saves immediately (own `SaveChangesAsync`). This is intentional — audit writes are never batched with business transaction saves, to ensure they survive even if the outer transaction rolls back.

---

### `RoleRepository<TUser>`

Implements `IRoleRepository`.

- `GetAllAsync()` eagerly loads `RolePermissions → Permission` so permission names are available without a second round-trip
- `GetRoleNamesByUserIdAsync(Guid userId)` — navigates `UserRoles → Role.Name`
- Duplicate guard in `AssignPermissionAsync` and `AssignRoleToUserAsync` — silently skips if the relation already exists (idempotent)

---

### `PermissionRepository<TUser>`

Implements `IPermissionRepository`.

`GetByUserIdAsync(Guid userId)` resolves permissions via:

```
UserRoles → Role → RolePermissions → Permission
```

Distinct is applied to de-duplicate permissions shared across multiple roles.

Results sorted by `Resource ASC, Action ASC` for consistent ordering.

---

## Services

### `AuthService<TUser>`

Implements `IAuthService<TUser>`. The central auth service.

**`RegisterAsync` flow:**
1. Parse `Identifier` into email / phone / username (same logic as repository resolver)
2. Check if user already exists via `GetByIdentifierAsync`
3. Hash password via `IPasswordHasher`
4. Set `NormalizedEmail`, `NormalizedUserName`, `NormalizedPhoneNumber`
5. Persist in a transaction
6. Audit `UserRegistration` success/failure
7. Raise `IAuthEventHandler.OnUserCreatedAsync`

**`LoginAsync` flow:**
1. Look up user by identifier
2. Check `IsDeleted` → reject with non-revealing message
3. Check `IsActive` → reject
4. Check lockout via `ILockoutPolicy.IsLockedOut`
5. Verify password via `IPasswordHasher.VerifyPassword`
6. On failure: `RecordFailedAttempt`, check if newly locked → raise `OnAccountLockedAsync`
7. On success: `ResetAttempts`, set `LastLoginAt`
8. Resolve roles via `IRoleRepository.GetRoleNamesByUserIdAsync`
9. Resolve permissions via `IPermissionResolver.GetPermissionsAsync`
10. Enrich claims via `IUserClaimsEnricher.EnrichAsync`
11. Create refresh token record (SHA-256 hash stored, raw value returned once)
12. Generate JWT with roles + permissions + `project_id`
13. Audit `Login` success/failure

**`RefreshTokenAsync` flow:**
1. Hash provided token → look up in DB
2. If revoked or expired → revoke entire family (replay protection) → reject
3. Check `IsDeleted` and `IsActive`
4. Revoke old token, create new token (rotation)
5. Re-resolve roles + permissions (picks up any role changes since last login)
6. Generate new JWT + refresh token pair

**`ChangePasswordAsync` flow:**
1. Load user
2. Verify `currentPassword` against stored hash
3. Hash `newPassword` and persist
4. Audit `PasswordChange`

**`EmergencyLoginAsync` flow:**
1. Verify `EmergencyAccess.Enabled=true` and key matches
2. Create a synthetic user stub (never touches DB)
3. Issue JWT with `SuperAdmin` role claim, TTL = `EmergencyAccess.TokenExpiryMinutes` (default 5)
4. Audit `EmergencyAccessUsed`

**`SanitizeUser()` — internal helper:**
Returns an anonymous object excluding `PasswordHash`, `TwoFactorSecret`, `NormalizedEmail`, `NormalizedUserName`, `NormalizedPhoneNumber`. Never call `.User` and cast it back to `TUser` — it is intentionally opaque.

---

### `AdminService<TUser>`

Implements `IAdminService`. Called from `AuthPackage.AdminAPI` endpoints.

Every method:
1. Performs the operation
2. Writes an `AuditLog` record via `IAuditLogger`
3. May raise an `IAuthEventHandler` event

**Soft delete** (`SoftDeleteUserAsync`) sets both `IsDeleted=true` and `IsActive=false`. The user cannot log in after this and does not appear in `GetAllAsync` (which filters `IsDeleted=false`).

**`CreatePermissionAsync`** automatically splits `Name` on `.` to populate `Resource` and `Action`:

```csharp
"Users.Read" → Resource = "Users", Action = "Read"
```

---

### `EnvStartupValidator`

Must be called explicitly via `UseAuthPackage<TUser>()` (done automatically) or manually:

```csharp
var validator = app.Services.GetRequiredService<EnvStartupValidator>();
validator.Validate(); // throws InvalidOperationException if validation fails
```

**Validates:**
- `AUTH_JWT_SECRET` not empty
- `AUTH_JWT_ISSUER` not empty
- `AUTH_JWT_AUDIENCE` not empty
- `AUTH_DB_PROVIDER` not empty
- `AUTH_DB_CONNECTION_STRING` not empty
- `AUTH_ENV_SECRET` not empty
- If `AUTH_EMERGENCY_ACCESS_ENABLED=true` → `AUTH_EMERGENCY_ACCESS_KEY` must be set

**Warns but does not fail:**
- `AUTH_PROJECT_ID` not set (multi-project isolation will be disabled)

---

### `TokenCleanupService<TUser>`

`BackgroundService` that runs every 24 hours. Calls `DeleteExpiredAsync(DateTime.UtcNow.AddDays(-30))` to prune revoked and expired refresh tokens.

No configuration required — registered automatically.

---

## Strategies (Default Implementations)

All strategies implement the corresponding interface from `AuthPackage.Core`. They are registered via `TryAdd`, so replacing any of them is a one-line change in `Program.cs` before calling `AddAuthPackage`.

### `BCryptPasswordHasher`

Uses `BCrypt.Net.BCrypt` with default work factor (10).

```csharp
// Override:
builder.Services.AddScoped<IPasswordHasher, Argon2PasswordHasher>();
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

### `TokenGenerator`

Claims embedded in every JWT:
- `sub` / `NameIdentifier` → `user.Id`
- `jti` → new `Guid` (prevents token replay at JWT level)
- `email` → `user.Email`
- `name` → `user.UserName ?? user.FullName`
- `role` → one claim per role (standard `ClaimTypes.Role`)
- `permission` → one claim per permission (custom `"permission"` claim type)
- `project_id` → from `AuthPackageOptions.ProjectId`
- Any claims from `IUserClaimsEnricher`

Emergency tokens use `overrideExpiryMinutes` (5 minutes).

### `DefaultLockoutPolicy`

- Increments `FailedLoginAttempts` on each failed password check
- Sets `LockoutEnd = DateTime.UtcNow.AddMinutes(LockoutMinutes)` when `FailedLoginAttempts >= MaxFailedAttempts`
- `IsLockedOut` returns `false` if `LockoutEnd` is in the past (auto-expiring lockout)
- `ResetAttempts` clears both `FailedLoginAttempts = 0` and `LockoutEnd = null`

Default thresholds: 5 attempts, 15-minute lockout. Override via options:

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration, opt =>
{
    opt.Lockout.MaxFailedAttempts = 3;
    opt.Lockout.LockoutMinutes = 30;
});
```

### `DefaultAuditLogger`

Writes to `IAuditLogRepository`. Skips write if `AuditOptions.EnableAuditLogging = false`.

Note: Each audit write calls `SaveChangesAsync` independently — intentionally outside outer transactions.

### `DefaultAuthEventHandler`

Logs via `ILogger`. No side effects. Replace with your own to trigger emails, webhooks, or notifications:

```csharp
public class MyEventHandler : IAuthEventHandler
{
    public async Task OnUserCreatedAsync(BaseAuthUser user)
    {
        await _emailService.SendWelcomeEmailAsync(user.Email!);
    }
    // ... implement the rest
}
```

### `DefaultPermissionResolver`

- `IsSuperAdmin(roles)` → returns `true` if any role equals `"SuperAdmin"` (case-insensitive)
- `HasPermissionAsync` → returns `true` immediately for SuperAdmin. Otherwise queries DB for user's permissions.
- `GetPermissionsAsync` → returns ALL permissions for SuperAdmin. Otherwise queries user's role-permission chain.

### `DefaultUserClaimsEnricher`

Returns `Enumerable.Empty<Claim>()`. Replace to inject custom claims per project.

---

## Extending the DB Schema

When adding fields to `ApplicationUser`, create a migration in your consumer project:

```bash
dotnet ef migrations add AddDepartmentToUser \
  --project YourApp \
  --context AuthDbContext`1[YourApp.MyUser]
```

Or use a separate `DbContext` that inherits from `AuthDbContext<MyUser>` and adds your extra configurations.
