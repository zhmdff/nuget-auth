# Zhmdff.Auth v2.0.0 — Usage Guide

## Installation

```bash
dotnet add package Zhmdff.Auth --version 2.0.0
```

---

## Required Environment Variables

Set these before starting your application. The package will **fail-fast on startup** if any required variable is missing.

| Variable | Required | Description |
|---|---|---|
| `AUTH_JWT_SECRET` | ✅ | JWT signing key (min 32 chars recommended) |
| `AUTH_JWT_ISSUER` | ✅ | JWT issuer (`https://yourapp.com`) |
| `AUTH_JWT_AUDIENCE` | ✅ | JWT audience (`https://yourapp.com`) |
| `AUTH_JWT_EXP_MINUTES` | ❌ | JWT expiry minutes (default: 60) |
| `AUTH_REFRESH_TOKEN_EXP_DAYS` | ❌ | Refresh token expiry days (default: 7) |
| `AUTH_DB_PROVIDER` | ✅ | `postgres` or `mssql` |
| `AUTH_DB_CONNECTION_STRING` | ✅ | Full EF Core connection string |
| `AUTH_ENV_SECRET` | ✅ | Secret to verify ENV integrity |
| `AUTH_PROJECT_ID` | ❌ | Unique project ID embedded in every JWT claim |
| `AUTH_SUPERADMIN_USERNAME` | ❌ | SuperAdmin username (for seeder) |
| `AUTH_SUPERADMIN_EMAIL` | ❌ | SuperAdmin email (for seeder) |
| `AUTH_SUPERADMIN_PHONE` | ❌ | SuperAdmin phone (for seeder) |
| `AUTH_SUPERADMIN_PASSWORD` | ❌ | SuperAdmin plain password (hashed internally, never logged) |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | ❌ | `true` to enable seeder |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | ❌ | `true` to enable emergency access |
| `AUTH_EMERGENCY_ACCESS_KEY` | ❌ | Key for emergency access header |

---

## Basic Setup

```csharp
// Program.cs
using AuthPackage.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Register all auth services (ENV-first config)
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);

var app = builder.Build();

// Validate ENV and optionally apply migrations
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: true);

app.UseAuthentication();
app.UseAuthorization();

// Map /auth/* endpoints (register, login, refresh, logout, change-password)
app.MapAuthEndpoints<ApplicationUser>();

// Map /admin/* endpoints (requires authentication + permissions)
app.MapAdminEndpoints();

app.Run();
```

---

## Database Provider Selection

The provider is selected entirely via ENV:

```env
# PostgreSQL
AUTH_DB_PROVIDER=postgres
AUTH_DB_CONNECTION_STRING=Host=localhost;Database=mydb;Username=user;Password=pass

# MSSQL
AUTH_DB_PROVIDER=mssql
AUTH_DB_CONNECTION_STRING=Server=.;Database=mydb;Trusted_Connection=True;
```

No code changes needed when switching providers.

---

## Custom User Model

You can extend `ApplicationUser` to add project-specific fields:

```csharp
public class MyUser : ApplicationUser
{
    public string? Department { get; set; }
    public string? AvatarUrl { get; set; }
}

// Register with your custom type
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);
app.MapAuthEndpoints<MyUser>();
```

---

## Authentication Endpoints

All endpoints under `/auth/` are rate-limited and allow anonymous access.

### POST `/auth/register`
```json
{
  "identifier": "user@example.com",
  "password": "SecurePass123!",
  "fullName": "John Doe"
}
```

**Identifier Detection:**
- Contains `@` → treated as **email**
- Starts with digits or `+` → treated as **phone**
- Otherwise → treated as **username**

You can also pass explicit fields:
```json
{
  "identifier": "",
  "password": "...",
  "email": "john@example.com",
  "userName": "johnny",
  "phoneNumber": "+994501234567"
}
```

### POST `/auth/login`
```json
{
  "identifier": "user@example.com",
  "password": "SecurePass123!"
}
```

**Response:**
```json
{
  "accessToken": "eyJ...",
  "refreshToken": "...",
  "user": { "id": "...", "email": "...", "roles": [] },
  "roles": ["Admin"],
  "permissions": ["Users.Read", "Roles.Create"]
}
```

### POST `/auth/refresh`
- Reads `RefreshToken` cookie (if cookies enabled) **or** JSON body:
```json
{ "refreshToken": "..." }
```

### POST `/auth/logout`
Revokes the entire token family.

### POST `/auth/change-password` *(requires JWT)*
```json
{ "currentPassword": "old", "newPassword": "new" }
```

---

## Multi-Identifier Login

The login resolver normalizes and detects:

| Input | Detection | Normalized lookup |
|---|---|---|
| `user@email.com` | Email (contains `@`) | `UPPER(NormalizedEmail)` |
| `+994501234567` | Phone (digits + `+`) | `NormalizedPhoneNumber` |
| `john_doe` | Username (fallback) | `UPPER(NormalizedUserName)` |

---

## SuperAdmin Seeder

Set ENV and on startup the seeder will:
1. Check if any user has the `SuperAdmin` role
2. If none found → create user from ENV + assign `SuperAdmin` role
3. Log success (never logs the password)

```env
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME=superadmin
AUTH_SUPERADMIN_EMAIL=admin@yourapp.com
AUTH_SUPERADMIN_PASSWORD=StrongPassword123!
```

**SuperAdmin bypasses all permission checks automatically.**

---

## Dynamic Roles & Permissions

### Permission Format
```
Resource.Action
Users.Read
Users.Write
Roles.Create
Audit.View
```

### Admin API Endpoints

All protected by JWT + permission checks. SuperAdmin bypasses all.

| Method | Path | Permission Required |
|---|---|---|
| `GET` | `/admin/users` | `Users.Read` |
| `PATCH` | `/admin/users/{id}/status` | `Users.Write` |
| `DELETE` | `/admin/users/{id}` | `Users.Write` |
| `PATCH` | `/admin/users/{id}/roles` | `Roles.Assign` |
| `GET` | `/admin/roles` | `Roles.Read` |
| `POST` | `/admin/roles` | `Roles.Create` |
| `POST` | `/admin/roles/{roleId}/permissions/{permId}` | `Roles.Create` |
| `DELETE` | `/admin/roles/{roleId}/permissions/{permId}` | SuperAdmin only |
| `GET` | `/admin/permissions` | `Permissions.Read` |
| `POST` | `/admin/permissions` | `Permissions.Create` |
| `GET` | `/admin/audit` | `Audit.View` |

### Assign Role to User
```http
PATCH /admin/users/{userId}/roles
Authorization: Bearer {token}

{ "roleId": "...", "action": "assign" }     // or "remove"
```

### Audit Log Filters
```http
GET /admin/audit?userId=...&actionType=Login&isSuccess=false&from=2026-01-01&to=2026-02-01&page=1&pageSize=50
```

---

## Emergency Access

For break-glass scenarios only. Every use is audited.

```env
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=your-very-secret-key
```

**Register middleware BEFORE `UseAuthentication()`:**
```csharp
app.UseEmergencyAccess<ApplicationUser>();
app.UseAuthentication();
```

**Usage:**
```http
GET /any-path
X-Auth-Emergency: your-very-secret-key
```

Returns a **5-minute** SuperAdmin JWT. All attempts (success and failure) are logged to the audit table as `EmergencyAccessUsed`.

---

## Extensibility Hooks

Override any default behavior by registering your implementation **before** calling `AddAuthPackage`:

```csharp
// Custom audit logger (e.g. write to external service)
builder.Services.AddScoped<IAuditLogger, MyCustomAuditLogger>();

// Custom event handler (e.g. send welcome email on register)
builder.Services.AddScoped<IAuthEventHandler, MyEventHandler>();

// Custom permission resolver (e.g. tenant-based)
builder.Services.AddScoped<IPermissionResolver, MyPermissionResolver>();

// Custom claims enricher (e.g. inject tenant ID into JWT)
builder.Services.AddScoped<IUserClaimsEnricher, MyClaimsEnricher>();

// Then register the package
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

### Example: Custom Claims Enricher
```csharp
public class TenantClaimsEnricher : IUserClaimsEnricher
{
    public Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user)
    {
        // Cast to your user type and add custom claims
        if (user is MyUser myUser)
        {
            return Task.FromResult<IEnumerable<Claim>>(new[]
            {
                new Claim("tenant_id", myUser.TenantId.ToString()),
                new Claim("department", myUser.Department ?? "")
            });
        }
        return Task.FromResult(Enumerable.Empty<Claim>());
    }
}
```

---

## Security Features

- **Refresh token rotation** — old token is revoked on each use
- **Token family revocation** — replay attack detection revokes entire family
- **Account lockout** — configurable max attempts + lockout duration
- **Soft delete** — `IsDeleted=true` blocks login without DB deletion
- **IsActive flag** — deactivate accounts without deletion
- **SameSite=Strict cookies** — default cookie policy
- **Rate limiting** — fixed window on `/auth/*` endpoints
- **Never logs passwords or raw tokens** — audit logs are safe
- **SQL injection prevention** — all queries via EF Core parameterized
- **Project ID claim** — every JWT contains `project_id` for multi-project isolation

---

## Migrations

```bash
# Add a migration
dotnet ef migrations add InitialCreate \
  --project src/AuthPackage.Infrastructure \
  --startup-project YourApp

# Apply migrations
dotnet ef database update \
  --project src/AuthPackage.Infrastructure \
  --startup-project YourApp
```

Or use `applyMigrationsOnStartup: true` in `UseAuthPackage<TUser>()`.

---

## Audit Log Action Types

| ActionType | Description |
|---|---|
| `UserRegistration` | Register success/failure |
| `Login` | Login success/failure |
| `TokenRefresh` | Token refresh success/failure |
| `PasswordChange` | Password change |
| `RoleAssigned` | Role assigned to user |
| `RoleRemoved` | Role removed from user |
| `RoleCreated` | New role created |
| `PermissionCreated` | New permission created |
| `PermissionAssignedToRole` | Permission linked to role |
| `PermissionRemovedFromRole` | Permission unlinked from role |
| `UserActivated` | User account activated |
| `UserDeactivated` | User account deactivated |
| `UserSoftDeleted` | User soft-deleted |
| `SuperAdminSeed` | SuperAdmin seeder ran |
| `EmergencyAccessUsed` | Emergency access token issued |
