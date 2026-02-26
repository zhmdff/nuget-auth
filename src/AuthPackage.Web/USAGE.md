# AuthPackage.Web — Developer Reference

## Overview

`AuthPackage.Web` is the integration layer that bundles all other packages (`Core`, `Infrastructure`, `Seeder`, `EmergencyAccess`, `AdminAPI`) into the `Zhmdff.Auth` NuGet package. It provides:

- `AddAuthPackage<TUser>()` — registers all services, EF context, JWT auth, rate limiter
- `UseAuthPackage<TUser>()` — validates ENV, optionally applies migrations
- `MapAuthEndpoints<TUser>()` — mounts `/auth/*` endpoints
- ENV-first configuration binding from environment variables or `IConfiguration`

---

## Installation

```bash
dotnet add package Zhmdff.Auth
```

---

## Environment Variables

The package reads these ENV variables at startup. Values from ENV take priority over code-configured options.

### Required (app fails to start without these)

| Variable | Description |
|---|---|
| `AUTH_JWT_SECRET` | JWT signing key — minimum 32 characters recommended |
| `AUTH_JWT_ISSUER` | Token issuer, typically your app URL |
| `AUTH_JWT_AUDIENCE` | Token audience, typically your app URL |
| `AUTH_DB_PROVIDER` | `postgres` or `mssql` |
| `AUTH_DB_CONNECTION_STRING` | Full EF Core connection string |
| `AUTH_ENV_SECRET` | Used to verify ENV integrity in audits |

### Optional

| Variable | Default | Description |
|---|---|---|
| `AUTH_JWT_EXP_MINUTES` | `60` | JWT lifespan in minutes |
| `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token lifespan in days |
| `AUTH_PROJECT_ID` | *(empty)* | Embedded in every JWT as `project_id` claim; warned if absent |
| `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `false` | Enable SuperAdmin seeder |
| `AUTH_SUPERADMIN_USERNAME` | *(empty)* | SuperAdmin username |
| `AUTH_SUPERADMIN_EMAIL` | *(empty)* | SuperAdmin email |
| `AUTH_SUPERADMIN_PHONE` | *(empty)* | SuperAdmin phone |
| `AUTH_SUPERADMIN_PASSWORD` | *(empty)* | Plain password — hashed internally, never logged |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enable emergency access header |
| `AUTH_EMERGENCY_ACCESS_KEY` | *(empty)* | Key for `X-Auth-Emergency` header |

---

## Full Setup Example

```csharp
// Program.cs
using AuthPackage.Web.Extensions;
using AuthPackage.AdminAPI;
using AuthPackage.EmergencyAccess;

var builder = WebApplication.CreateBuilder(args);

// Optional: add CORS before auth
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(p => p
        .WithOrigins("https://admin.myapp.com")
        .AllowCredentials()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

// Register all auth services
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);

var app = builder.Build();

app.UseCors();
app.UseRateLimiter();

// Validate ENV and optionally apply EF migrations
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: true);

// Emergency access MUST be before UseAuthentication
app.UseEmergencyAccess<ApplicationUser>();

app.UseAuthentication();
app.UseAuthorization();

// Public auth endpoints
app.MapAuthEndpoints<ApplicationUser>();

// Protected admin endpoints
app.MapAdminEndpoints();

app.Run();
```

---

## `AddAuthPackage<TUser>()`

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(
    builder.Configuration,          // IConfiguration — reads ENV variables
    opt =>                          // optional code-based overrides
    {
        opt.Lockout.MaxFailedAttempts = 3;
        opt.Cookie.SameSite = "Strict";
    });
```

**What this registers:**

| Service | Lifetime | Interface |
|---|---|---|
| `AuthDbContext<TUser>` | Scoped | EF Core context |
| `UserRepository<TUser>` | Scoped | `IUserRepository<TUser>` |
| `RefreshTokenRepository<TUser>` | Scoped | `IRefreshTokenRepository` |
| `AuditLogRepository<TUser>` | Scoped | `IAuditLogRepository` |
| `RoleRepository<TUser>` | Scoped | `IRoleRepository` |
| `PermissionRepository<TUser>` | Scoped | `IPermissionRepository` |
| `TokenGenerator` | Scoped | `ITokenGenerator` |
| `BCryptPasswordHasher` | Scoped | `IPasswordHasher` |
| `DefaultLockoutPolicy` | Scoped | `ILockoutPolicy` |
| `DefaultAuditLogger` | Scoped | `IAuditLogger` |
| `DefaultAuthEventHandler` | Scoped | `IAuthEventHandler` |
| `DefaultPermissionResolver` | Scoped | `IPermissionResolver` |
| `DefaultUserClaimsEnricher` | Scoped | `IUserClaimsEnricher` |
| `AuthService<TUser>` | Scoped | `IAuthService<TUser>` |
| `AdminService<TUser>` | Scoped | `IAdminService` |
| `EnvStartupValidator` | Singleton | — |
| `TokenCleanupService<TUser>` | Hosted | `IHostedService` |
| `SuperAdminSeeder<TUser>` | Hosted | `IHostedService` (conditional) |

All services are registered via `TryAdd` — you can override any of them by registering your own implementation **before** calling `AddAuthPackage`.

---

## `UseAuthPackage<TUser>()`

```csharp
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: false);
```

- Runs `EnvStartupValidator.Validate()` — throws `InvalidOperationException` if required ENV vars are missing, stopping the application before it accepts any traffic
- If `applyMigrationsOnStartup: true`, calls `db.Database.Migrate()` on startup
- Returns the `WebApplication` for chaining

---

## `MapAuthEndpoints<TUser>()`

Mounts these routes under `/auth/`:

| Method | Path | Auth | Rate Limited | Description |
|---|---|---|---|---|
| `POST` | `/auth/register` | Anonymous | Yes | Register new user |
| `POST` | `/auth/login` | Anonymous | Yes | Login, get tokens |
| `POST` | `/auth/refresh` | Anonymous | Yes | Rotate refresh token |
| `POST` | `/auth/logout` | Anonymous | Yes | Revoke token family |
| `POST` | `/auth/change-password` | JWT required | No | Change own password |

### POST `/auth/register`

```json
{
  "identifier": "user@example.com",
  "password": "SecurePass123!",
  "fullName": "John Doe",
  "email": null,
  "userName": null,
  "phoneNumber": null
}
```

`identifier` is auto-detected:
- Contains `@` → email
- All digits / digits with `+` → phone
- Otherwise → username

You can bypass detection by setting `email`, `userName`, or `phoneNumber` directly.

**Success response:**

```json
{ "user": { "id": "uuid", "email": "...", ... } }
```

### POST `/auth/login`

```json
{ "identifier": "user@example.com", "password": "SecurePass123!" }
```

**Success response:**

```json
{
  "accessToken": "eyJ...",
  "refreshToken": "...",
  "user": { ... },
  "roles": ["Editor"],
  "permissions": ["Users.Read", "Roles.Read"]
}
```

If cookie mode is enabled, `refreshToken` is also set as an `HttpOnly` cookie (`auth_refresh`). The `refreshToken` field in the body is still returned for clients that prefer header-based storage.

### POST `/auth/refresh`

Reads refresh token from:
1. Cookie named `auth_refresh` (if `UseCookies=true`)
2. JSON body fallback: `{ "refreshToken": "..." }`

On success, rotates the refresh token (old one revoked, new one issued).

### POST `/auth/logout`

Revokes the entire token family of the presented refresh token. All active sessions using tokens from the same family are invalidated.

### POST `/auth/change-password`

Requires valid JWT.

```json
{ "currentPassword": "old", "newPassword": "new-secure-pass" }
```

---

## Cookie Configuration

When `UseCookies=true` (default), the refresh token is stored in an `HttpOnly` cookie in addition to the JSON response body.

Default cookie settings:

| Property | Value |
|---|---|
| `CookieName` | `auth_refresh` |
| `HttpOnly` | `true` |
| `Secure` | `true` |
| `SameSite` | `Strict` |
| `Expires` | `DateTime.UtcNow + RefreshToken.ExpiryDays` |

Customize:

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration, opt =>
{
    opt.Cookie.UseCookies = true;
    opt.Cookie.SameSite = "Lax";  // for cross-origin setups
    opt.Cookie.Secure = true;
});
```

---

## Rate Limiting

Applied automatically to all `/auth/*` endpoints using ASP.NET's built-in fixed-window rate limiter.

Default policy (`AuthPolicy`):

| Property | Value |
|---|---|
| `PermitLimit` | 10 requests |
| `Window` | 60 seconds |
| `QueueLimit` | 0 (no queue) |
| Rejection code | `429 Too Many Requests` |

Override:

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration, opt =>
{
    opt.RateLimit.PermitLimit = 5;
    opt.RateLimit.WindowSeconds = 30;
});
```

Disable entirely:

```csharp
opt.RateLimit.EnableRateLimiting = false;
```

Make sure to call `app.UseRateLimiter()` if enabled.

---

## Authorization Policies

Registered automatically:

| Policy | Who passes |
|---|---|
| `SuperAdminOnly` | Users with `SuperAdmin` role |
| `AdminOrSuperAdmin` | Users with `Admin` or `SuperAdmin` role |
| `Authenticated` | Any valid JWT |

Use in your own endpoints:

```csharp
app.MapGet("/dashboard", () => "Hello Admin")
   .RequireAuthorization("AdminOrSuperAdmin");
```

Or for permission-based authorization use `IPermissionResolver` directly in your handlers:

```csharp
app.MapGet("/reports", async (IPermissionResolver resolver, HttpContext ctx) =>
{
    var userId = Guid.Parse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var roles = ctx.User.FindAll(ClaimTypes.Role).Select(c => c.Value);

    if (!resolver.IsSuperAdmin(roles) &&
        !await resolver.HasPermissionAsync(userId, "Reports.View"))
        return Results.Forbid();

    return Results.Ok("reports data");
});
```

---

## Extensibility — Replacing Defaults

All defaults are registered with `TryAdd`. Register your replacement **before** `AddAuthPackage`:

```csharp
// Custom event handler: send welcome email
builder.Services.AddScoped<IAuthEventHandler, MyEventHandler>();

// Custom permission resolver: tenant-aware
builder.Services.AddScoped<IPermissionResolver, TenantPermissionResolver>();

// Custom claims enricher: add tenant/org claims to JWT
builder.Services.AddScoped<IUserClaimsEnricher, TenantClaimsEnricher>();

// Custom audit logger: also write to external SIEM
builder.Services.AddScoped<IAuditLogger, SiemAuditLogger>();

// Custom password hasher: Argon2id
builder.Services.AddScoped<IPasswordHasher, Argon2PasswordHasher>();

// Then register the package — TryAdd will skip already-registered interfaces
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

---

## Multi-Project Setup

If you run multiple applications against the same auth backend, use `AUTH_PROJECT_ID`:

```env
# App 1
AUTH_PROJECT_ID=crm

# App 2
AUTH_PROJECT_ID=erp
```

Each JWT will contain a `project_id` claim. Your admin UI (or custom middleware) can reject tokens issued for a different project ID.

```csharp
// Custom middleware example
app.Use(async (ctx, next) =>
{
    var projectId = ctx.User.FindFirstValue("project_id");
    if (projectId != "crm")
    {
        ctx.Response.StatusCode = 401;
        return;
    }
    await next();
});
```

---

## Security Recommendations

**HTTPS:**

```csharp
app.UseHttpsRedirection();
app.UseHsts();
```

**CORS — restrict origins:**

```csharp
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(p => p
        .WithOrigins("https://admin.yourapp.com")
        .AllowCredentials()));
```

**CSRF — when using cookies:**

SameSite=Strict (the default) provides strong CSRF protection for same-origin requests. For cross-origin Next.js frontends using cookies, use SameSite=Lax + validate the `Origin` header.

**Token expiry:**

- Keep `AUTH_JWT_EXP_MINUTES` short (15–60 minutes)
- Use refresh tokens for persistent sessions
- Never increase emergency token expiry above 5 minutes in production

**Secrets rotation:**

- Rotate `AUTH_JWT_SECRET` during low-traffic windows (invalidates all existing JWTs)
- Rotate `AUTH_EMERGENCY_ACCESS_KEY` after every use
- Do not commit any `AUTH_*` values to source control
