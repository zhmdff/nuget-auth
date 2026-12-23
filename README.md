# Zhmdff.Auth

**Version:** `5.0.0` | **Target Frameworks:** `net6.0;net8.0;net10.0` | **License:** MIT

Modular authentication and identity management library for ASP.NET Core. Provides JWT authentication with rotating refresh tokens, dynamic RBAC, multi-identifier login (email, phone, username), TOTP 2FA, device trust, social OAuth, password reset via email OTP, emergency break-glass access, batch audit logging, and pre-built Minimal API endpoints.

---

## Packages

| Package | Purpose | ASP.NET Core Required |
| :-- | :-- | :-- |
| [`Zhmdff.Auth`](https://www.nuget.org/packages/Zhmdff.Auth) | Minimal API endpoints, middleware, JWT/CORS/rate-limit/antiforgery setup, permission authorization policies | Yes |
| [`Zhmdff.Auth.Core`](https://www.nuget.org/packages/Zhmdff.Auth.Core) | Entities, DTOs, interfaces, configuration options, and helpers | No |
| [`Zhmdff.Auth.Infrastructure`](https://www.nuget.org/packages/Zhmdff.Auth.Infrastructure) | EF Core `AuthDbContext<TUser>`, repositories, services, mail senders, OAuth providers, and default strategies (`AddAuthPackageCore`) | No |
| [`Zhmdff.Auth.Infrastructure.Design`](https://www.nuget.org/packages/Zhmdff.Auth.Infrastructure.Design) | Design-time `dotnet ef` factory (`BaseAuthDbContextFactory`) — `net8.0` and `net10.0` | No |

> **Non-web / mobile / AOT consumers:** Reference only `Zhmdff.Auth.Core` and `Zhmdff.Auth.Infrastructure`. Neither pulls in `Microsoft.AspNetCore.App` or `Microsoft.EntityFrameworkCore.Design`.

---

## Installation

```bash
dotnet add package Zhmdff.Auth
```

For `dotnet ef migrations` on a separate backend project:

```bash
dotnet add package Zhmdff.Auth.Infrastructure.Design
```

---

## Quick Start

### 1. Define Your User Entity

Inherit from `BaseAuthUser` to add custom properties (or use `ZhmdffAuthUser` directly).

```csharp
using Zhmdff.Auth;

public class ApplicationUser : BaseAuthUser
{
    public string? CompanyName { get; set; }
}
```

### 2. Define Your DbContext

Inherit from `AuthDbContext<TUser>` to include all auth tables (`Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `RefreshTokens`, `DeviceTrustTokens`, `UserSocialAccounts`, `PasswordResetOtps`, `PasswordHistories`, `AuditLogs`).

```csharp
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

public class AppDbContext : AuthDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}
```

### 3. Register Services, Middleware, and Endpoints (`Program.cs`)

```csharp
using Zhmdff.Auth;

var builder = WebApplication.CreateBuilder(args);

// Registers DbContext, repositories, services, JWT auth, RBAC policies, CORS, antiforgery, JSON (PascalCase)
builder.Services.AddAuthPackage<ApplicationUser, AppDbContext>(builder.Configuration);

// Optional code-based overrides:
// builder.Services.AddAuthPackage<ApplicationUser, AppDbContext>(builder.Configuration, opt =>
// {
//     opt.CorsPolicyName = "MyAppPolicy";
//     opt.Cookie.PerOrigin = true;
// });

var app = builder.Build();

// Validates startup config, optionally runs EF migrations, and wires CORS, rate limiting,
// emergency access middleware, antiforgery, and security headers.
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: false);

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints<ApplicationUser>();   // /auth/*
app.MapAdminEndpoints<ApplicationUser>();  // /admin/*

app.Run();
```

#### PostgreSQL: use snake_case names

The unique indexes filter on a column named `is_deleted`, so PostgreSQL projects need snake_case names. Without them the first migration fails. Install `EFCore.NamingConventions` (the version that matches your EF Core) and register the context **before** `AddAuthPackage`, which then skips its own setup:

```csharp
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

builder.Services.AddAuthPackage<ApplicationUser, AppDbContext>(builder.Configuration);
```

Create migrations from this context. `BaseAuthDbContextFactory` does not apply the naming convention.

Do not turn on `EnableRetryOnFailure`. The package opens its own transactions, and EF Core refuses that together with automatic retry.

### 4. Production `appsettings.json` Template

```json
{
  "Auth": {
    "Preset": "Public",
    "ProjectId": "MY_UNIQUE_APP_ID",
    "EnvSecret": "SUPER_SECRET_ENV_KEY",
    "FrontendUrl": "https://app.myapp.com",
    "BackendUrl": "https://api.myapp.com",
    "Jwt": {
      "SecretKey": "YOUR_LONG_RANDOM_SECRET_KEY_AT_LEAST_32_CHARS",
      "Issuer": "https://api.myapp.com",
      "Audience": "https://app.myapp.com",
      "ExpiryMinutes": 60
    },
    "RefreshToken": {
      "ExpiryDays": 7,
      "ReuseGraceSeconds": 15,
      "TokenCleanupIntervalHours": 24
    },
    "Database": {
      "Provider": "postgres",
      "ConnectionString": "Host=localhost;Database=myapp;Username=postgres;Password=secret"
    },
    "SuperAdmin": {
      "Username": "admin",
      "Email": "admin@myapp.com",
      "Password": "InitialSecurePassword123!",
      "CreateIfNotExists": true,
      "SeedPreset": "OnlySuperAdmin"
    },
    "Cookie": {
      "UseCookies": true,
      "CookieName": "auth_refresh",
      "PerOrigin": false,
      "HttpOnly": true,
      "Secure": true,
      "SameSite": "None"
    }
  }
}
```

---

## Architecture & Lifecycle

```mermaid
flowchart TD
    Client["Web / Mobile Client"] --> Middleware["UseAuthPackage<br/>(CORS, RateLimit, Emergency, Antiforgery, Headers)"]
    Middleware --> Auth["UseAuthentication / UseAuthorization"]
    Auth --> Endpoints["MapAuthEndpoints / MapAdminEndpoints"]
    Endpoints --> Facade["IAuthService / IAdminService"]
    Facade --> Services["Account / Token / Mfa / Reset Services"]
    Services --> Repos["Repositories (UnitOfWork)"]
    Repos --> DB[("SQL Server / PostgreSQL / SQLite")]
```

### What Happens Automatically

- **Configuration Binding:** `AuthPackageOptions.BindFromEnvironment` reads values in priority order:
  1. Hierarchical `appsettings.json` (`Auth:Jwt:SecretKey`)
  2. Flat `appsettings.json` (`AUTH_JWT_SECRET`)
  3. Environment variable (`AUTH_JWT_SECRET`)
- **Access Presets (`Auth:Preset`):**
  - `Public` (default): Anyone can register and log in.
  - `Restricted`: Only an authenticated `SuperAdmin` can register users. Everyone can log in.
  - `Solo`: Registration is disabled. Strictly only the configured `SuperAdmin` can log in.
- **Hosted Services:**
  - `TokenCleanupService<TUser>` — deletes refresh and device tokens 30 days after they expired or were revoked, codes after 2 days, and audit entries older than `Auth:Audit:RetentionDays` (interval via `Auth:RefreshToken:TokenCleanupIntervalHours`).
  - `AuditFlushService` — flushes buffered audit entries in batches when `Auth:Audit:EnableBatchLogging` is `true`.
  - `SuperAdminSeeder<TUser>` — creates the initial `SuperAdmin` and seeds roles when `Auth:SuperAdmin:CreateIfNotExists` is `true`.
- **Startup Validation:** `EnvStartupValidator` runs inside `UseAuthPackage` and fails fast on missing required configuration (e.g. `SuperAdmin` credentials in `Solo`/`Restricted` presets, credentials for enabled OAuth providers, or rate limiting enabled on `net6.0`).
- **JSON Convention:** Configures Minimal API JSON serialization to **PascalCase** (`PropertyNamingPolicy = null`) and omits `null` properties (`WhenWritingNull`) for cross-ecosystem consistency with `@zhmdff/auth-react`.
- **Distributed Tracing:** Emits `Activity` spans from `ActivitySource` named `"Zhmdff.Auth"` (e.g. token refresh timings). Zero overhead when no listener is attached.

### Key DI Lifetimes

| Service | Lifetime | Purpose |
| :-- | :-- | :-- |
| `IAuthService<TUser>` | Scoped | Primary facade (wrapped in `AuthServiceLoggingDecorator`) |
| `IAdminService` | Scoped | User, role, permission, and audit management |
| `IUnitOfWork<TUser>` | Scoped | Transactional boundary for EF Core operations |
| `ITokenGenerator` | Scoped | JWT access token and refresh token generation/hashing |
| `IPasswordHasher` | Scoped | BCrypt password hashing |
| `IPermissionResolver` | Scoped | Role/permission checks and `SuperAdmin` resolution |
| `IAuthorizationPolicyProvider` | Singleton | Dynamic `"permission:<name>"` policy provider |
| Sub-options (`JwtOptions`, `Cookie`, etc.) | Singleton | Pre-bound configuration objects |

---

## Configuration Reference

### Core & Identity

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Preset` | `AUTH_PRESET` | `Public` | `Public`, `Restricted`, or `Solo` |
| `Auth:ProjectId` | `AUTH_PROJECT_ID` | `""` | Unique project identifier embedded in JWT claims |
| `Auth:EnvSecret` | `AUTH_ENV_SECRET` | `""` | Secret for environment validation |
| `Auth:FrontendUrl` | `AUTH_FRONTEND_URL` | `""` | Frontend base URL (OAuth redirects, fallback CORS origin) |
| `Auth:BackendUrl` | `AUTH_BACKEND_URL` | `""` | Backend base URL (default OAuth callback base) |

### JWT, Refresh Tokens & Device Trust

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Jwt:SecretKey` | `AUTH_JWT_SECRET` | Required | Symmetric signing key (min 32 chars) |
| `Auth:Jwt:Issuer` | `AUTH_JWT_ISSUER` | `""` | Token issuer |
| `Auth:Jwt:Audience` | `AUTH_JWT_AUDIENCE` | `""` | Token audience |
| `Auth:Jwt:ExpiryMinutes` | `AUTH_JWT_EXP_MINUTES` | `60` | Access token lifetime in minutes. The account is checked on every request (one small database query), so tokens of deleted and deactivated users stop working at once |
| `Auth:RefreshToken:ExpiryDays` | `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token lifetime in days |
| `Auth:RefreshToken:RotateTokens` | — | `true` | Rotate refresh token on each use (code-only option) |
| `Auth:RefreshToken:ReuseGraceSeconds` | `AUTH_REFRESH_TOKEN_REUSE_GRACE_SECONDS` | `15` | Tolerate benign retry of just-rotated token (`0` = strict single-use) |
| `Auth:RefreshToken:TokenCleanupIntervalHours` | `AUTH_TOKEN_CLEANUP_INTERVAL_HOURS` | `24` | Background cleanup interval |
| `Auth:DeviceTrust:Enabled` | `AUTH_DEVICE_TRUST_ENABLED` | `false` | Enables `/auth/device/login` and `/auth/device/forget` |
| `Auth:DeviceTrust:ExpiryDays` | `AUTH_DEVICE_TRUST_EXPIRY_DAYS` | `90` | Device trust token lifetime in days |

### Database

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Database:Provider` | `AUTH_DB_PROVIDER` | `mssql` | `mssql`, `postgres`, or `sqlite` |
| `Auth:Database:ConnectionString` | `AUTH_DB_CONNECTION_STRING` | Required | EF Core connection string |
| `Auth:Database:MigrationsAssembly` | `AUTH_DB_MIGRATIONS_ASSEMBLY` | `null` | Assembly containing EF migrations |
| `Auth:Database:ExcludeSoftDeletedFromUniqueIndexes` | `AUTH_DB_EXCLUDE_SOFT_DELETED_UNIQUE` | `true` | Allow reusing email/username/phone after soft delete |

### SuperAdmin, Roles & Registration

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:SuperAdmin:Username` | `AUTH_SUPERADMIN_USERNAME` | `null` | Initial SuperAdmin username |
| `Auth:SuperAdmin:Email` | `AUTH_SUPERADMIN_EMAIL` | `null` | Initial SuperAdmin email |
| `Auth:SuperAdmin:Phone` | `AUTH_SUPERADMIN_PHONE` | `null` | Initial SuperAdmin phone |
| `Auth:SuperAdmin:Password` | `AUTH_SUPERADMIN_PASSWORD` | `null` | Initial SuperAdmin password |
| `Auth:SuperAdmin:CreateIfNotExists` | `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `true` | Run `SuperAdminSeeder` at startup |
| `Auth:SuperAdmin:SeedPreset` | `AUTH_SUPERADMIN_SEED_PRESET` | `OnlySuperAdmin` | `None`, `OnlySuperAdmin`, or `Full` |
| `Auth:Register:AllowAnonymous` | `AUTH_REGISTER_ALLOW_ANONYMOUS` | `true` | Allow public `/auth/register` |
| `Auth:Register:IssueTokenOnRegistration` | `AUTH_REGISTER_ISSUE_TOKEN` | `true` | Log the user in on registration (access and refresh token). Never when a logged-in caller creates the user |
| `Auth:Role:AllowMultipleRoles` | `AUTH_ROLE_ALLOW_MULTIPLE` | `false` | When `false`, assigning a new role replaces existing ones |
| `Auth:Role:EnablePermissionCaching` | `AUTH_PERMISSION_CACHING_ENABLED` | `true` | Cache resolved permissions via `IDistributedCache` |
| `Auth:Role:PermissionCacheMinutes` | `AUTH_PERMISSION_CACHE_MINUTES` | `5` | Permission cache TTL in minutes |

### Password Policy & Lockout

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Password:MinLength` | `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum length |
| `Auth:Password:RequireUppercase` | `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `false` | Require uppercase letter |
| `Auth:Password:RequireLowercase` | `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `false` | Require lowercase letter |
| `Auth:Password:RequireDigit` | `AUTH_PASSWORD_REQUIRE_DIGIT` | `false` | Require digit |
| `Auth:Password:RequireSpecialChar` | `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | Require special character |
| `Auth:Password:BcryptWorkFactor` | `AUTH_BCRYPT_WORK_FACTOR` | `11` | BCrypt cost factor |
| `Auth:Password:PasswordHistoryLimit` | — | `3` | Block reuse of last N passwords (`0` disables; code-only option) |
| `Auth:Password:RevokeSessionsOnChange` | `AUTH_PASSWORD_REVOKE_SESSIONS_ON_CHANGE` | `true` | Revoke all refresh tokens when password changes |
| `Auth:Lockout:MaxFailedAttempts` | `AUTH_LOCKOUT_MAX_ATTEMPTS` | `10` | Failed attempts before lockout |
| `Auth:Lockout:LockoutMinutes` | `AUTH_LOCKOUT_MINUTES` | `15` | Flat lockout duration (when progressive backoff disabled) |
| `Auth:Lockout:EnableProgressiveBackoff` | — | `true` | Escalate lockout: 5→1m, 10→15m, 20→60m (code-only option) |

### Cookies, CORS, Security Headers & Rate Limiting

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Cookie:UseCookies` | — | `true` | Deliver refresh token in `HttpOnly` cookie |
| `Auth:Cookie:CookieName` | `AUTH_COOKIE_NAME` | `auth_refresh` | Refresh cookie name |
| `Auth:Cookie:PerOrigin` | `AUTH_COOKIE_PER_ORIGIN` | `false` | Suffix cookie name with request `Origin` for multi-app APIs |
| `Auth:Cookie:HttpOnly` | `AUTH_COOKIE_HTTP_ONLY` | `true` | Prevent JS access to refresh cookie |
| `Auth:Cookie:Secure` | `AUTH_COOKIE_SECURE` | `true` | Transmit cookie over HTTPS only |
| `Auth:Cookie:SameSite` | `AUTH_COOKIE_SAME_SITE` | `Lax` (`None` in Production) | `Lax`, `Strict`, or `None` (adds `Partitioned` on `net8.0+`) |
| `Auth:Cors:PolicyName` | `AUTH_CORS_POLICY_NAME` | `null` | Use your own named CORS policy |
| `Auth:Cors:AllowedOrigins` | `AUTH_CORS_ALLOWED_ORIGINS` | `[FrontendUrl]` | Comma-separated origins |
| `Auth:Cors:AllowAnyOrigin` | `AUTH_CORS_ALLOW_ANY_ORIGIN` | `false` | Allow any origin (avoid in production) |
| `Auth:SecurityHeaders:Enable` | `AUTH_SECURITY_HEADERS_ENABLED` | `true` | Adds security headers and `XSRF-TOKEN` cookie |
| `Auth:SecurityHeaders:ContentSecurityPolicy` | `AUTH_SECURITY_HEADERS_CSP` | `default-src 'self'` | CSP header value |
| `Auth:RateLimit:EnableRateLimiting` | `AUTH_RATELIMIT_ENABLED` | `false` | Fixed-window limiter on `/auth/*`, counted per client IP and route (`net7.0+` only) |
| `Auth:RateLimit:PermitLimit` | `AUTH_RATELIMIT_PERMIT_LIMIT` | `10` | Requests allowed per window, per IP and route |
| `Auth:RateLimit:WindowSeconds` | `AUTH_RATELIMIT_WINDOW_SECONDS` | `60` | Window duration in seconds |
| `Auth:RateLimit:QueueLimit` | `AUTH_RATELIMIT_QUEUE_LIMIT` | `0` | Queued requests before `429` |

Behind a reverse proxy every request appears to come from the proxy's IP, so all users share one counter. Call `app.UseForwardedHeaders(...)` with your proxy's address in `KnownProxies` before `UseAuthPackage`.

### Password Reset (Email OTP)

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:PasswordReset:Enabled` | `AUTH_PASSWORD_RESET_ENABLED` | `false` | Maps forgot/verify/reset endpoints |
| `Auth:PasswordReset:MailProvider` | `AUTH_MAIL_PROVIDER` | `smtp` | `smtp`, `gmail`, `brevo`, or `mailgun` |
| `Auth:PasswordReset:OtpExpiryMinutes` | `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES` | `10` | OTP validity window |
| `Auth:PasswordReset:ResendCooldownSeconds` | `AUTH_PASSWORD_RESET_RESEND_COOLDOWN` | `60` | Time before another code can be sent |
| `Auth:PasswordReset:MaxOtpVerifyAttempts` | `AUTH_PASSWORD_RESET_MAX_OTP_ATTEMPTS` | `5` | Max failed OTP attempts, shared by `/verify-reset-code` and `/reset-password`. At most 5 codes are sent per user in 24 hours |
| `Auth:PasswordReset:FromAddress` | `AUTH_MAILGUN_FROM` | `null` | Sender email address |
| `Auth:PasswordReset:BrevoApiKey` | `AUTH_BREVO_API_KEY` | `""` | Brevo API key |
| `Auth:PasswordReset:MailgunDomain` | `AUTH_MAILGUN_DOMAIN` | `""` | Mailgun domain |
| `Auth:PasswordReset:MailgunApiKey` | `AUTH_MAILGUN_API_KEY` | `""` | Mailgun API key |
| `Auth:PasswordReset:Smtp:Host` | `AUTH_SMTP_HOST` | `""` | SMTP hostname |
| `Auth:PasswordReset:Smtp:Port` | `AUTH_SMTP_PORT` | `587` | SMTP port |
| `Auth:PasswordReset:Smtp:Username` | `AUTH_SMTP_USER` | `""` | SMTP username |
| `Auth:PasswordReset:Smtp:Password` | `AUTH_SMTP_PASSWORD` | `""` | SMTP password |
| `Auth:PasswordReset:Smtp:UseSsl` | `AUTH_SMTP_USE_SSL` | `true` | Use SSL/TLS |

### Email Confirmation

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:EmailConfirmation:Enabled` | `AUTH_EMAIL_CONFIRMATION_ENABLED` | `false` | Emails a code after registration and maps `/auth/email/send-code` and `/auth/email/confirm` |

The mail provider, code lifetime, attempts and cooldown come from the `Auth:PasswordReset` settings above, also when password reset itself is off. Registration succeeds even if the email cannot be sent.

Access tokens carry the claim `email_confirmed` (`true` or `false`). Refresh the token after confirming, then require it where you need it:

```csharp
builder.Services.AddAuthorization(o =>
    o.AddPolicy("ConfirmedEmail", p => p.RequireClaim("email_confirmed", "true")));
```

To change the text or language of the emails, register your own `IAuthEmailTemplates` before `AddAuthPackage`.

### OAuth (Social Login)

Set `Auth:OAuth:Enabled` (`AUTH_OAUTH_ENABLED`) to `true` **and** enable each provider you need. Routes are only mapped for enabled providers.

| Provider | Enable Key | Credentials Keys | Default Callback Path |
| :-- | :-- | :-- | :-- |
| Google | `AUTH_GOOGLE_ENABLED` | `AUTH_GOOGLE_CLIENT_ID`, `AUTH_GOOGLE_CLIENT_SECRET`, `AUTH_GOOGLE_REDIRECT_URI` | `/auth/google/callback` |
| GitHub | `AUTH_GITHUB_ENABLED` | `AUTH_GITHUB_CLIENT_ID`, `AUTH_GITHUB_CLIENT_SECRET`, `AUTH_GITHUB_REDIRECT_URI` | `/auth/github/callback` |
| Facebook | `AUTH_FACEBOOK_ENABLED` | `AUTH_FACEBOOK_CLIENT_ID`, `AUTH_FACEBOOK_CLIENT_SECRET`, `AUTH_FACEBOOK_REDIRECT_URI` | `/auth/facebook/callback` |
| Apple | `AUTH_APPLE_ENABLED` | `AUTH_APPLE_CLIENT_ID`, `AUTH_APPLE_TEAM_ID`, `AUTH_APPLE_KEY_ID`, `AUTH_APPLE_PRIVATE_KEY`, `AUTH_APPLE_REDIRECT_URI` | `/auth/apple/callback` |

#### Google and Apple login in a phone app

The phone's own login window gives the app an ID token, which the app sends to the server:

| Setting | Flat / Env Key | Purpose |
| :-- | :-- | :-- |
| `Auth:OAuth:Google:AllowedAudiences` | `AUTH_GOOGLE_ALLOWED_AUDIENCES` | Comma-separated client IDs (web, iOS, Android). Maps the Google phone routes; empty leaves them off |
| `Auth:OAuth:Apple:NativeClientId` | `AUTH_APPLE_NATIVE_CLIENT_ID` | The iOS bundle ID. Maps the Apple phone routes and `/auth/nonce` |
| `Auth:OAuth:TokenEncryptionKey` | `AUTH_TOKEN_ENCRYPTION_KEY` | 32 random bytes in base64 (`openssl rand -base64 32`). Required with `NativeClientId`; encrypts Apple's refresh token, which account deletion needs. Keep it: with another key, stored tokens can no longer be revoked |

For Apple, first call `/auth/nonce` and pass the value to Apple's login **unchanged**, because the ID token must contain exactly that nonce. Send `AuthorizationCode` right away, it expires after a few minutes. Apple gives the name to the app only on the first login, so send it as `FullName`.

If users hide their email, Apple forwards your mail only after you register the sender address in the Apple developer account.

Apple login in the browser needs a real HTTPS domain. Apple answers with a `POST` to `/auth/apple/callback`.

#### When the email already has an account

| Provider verified the email | Existing account | Result |
| :-- | :-- | :-- |
| Yes | Confirmed, has a password | Asks for the password (`LinkRequired`) |
| Yes | Confirmed, social login only | Links directly |
| Yes | Not confirmed | Asks for the password, or gives the account to the email owner when `Auth:OAuth:ReplaceUnconfirmedAccounts` (`AUTH_OAUTH_REPLACE_UNCONFIRMED`) is `true` |
| No | Any | Asks for the password |

`ReplaceUnconfirmedAccounts` is `false` by default. It removes the old password, sessions, 2FA, phone number and other social logins, so turn it on only in projects that confirm emails from the start. SuperAdmin accounts are never replaced. An access token issued earlier still works until it expires.

Google counts as verified for `@gmail.com` and Workspace addresses only. Facebook never counts, because it does not say whether the email is verified.

Callback paths can be customized via `Auth:OAuth:CallbackPaths:{Google|GitHub|Facebook|Apple}`.

### Account Deletion

The package has no route for this, because your app usually has its own data to delete too. Call it from your own endpoint:

```csharp
app.MapPost("/me/delete", async (AccountDeletionProof proof, ClaimsPrincipal caller, HttpContext http, IAuthService<AppUser> auth) =>
{
    var userId = Guid.Parse(caller.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var metadata = new RequestMetadata(http.Connection.RemoteIpAddress?.ToString(), http.Request.Headers.UserAgent.ToString());
    return Results.Ok(await auth.DeleteAccountAsync(userId, proof, metadata));
}).RequireAuthorization();
```

- **Proof:** `Password` when the user has one, otherwise `GoogleIdToken` or `Apple` from a new login with the linked account. Wrong passwords count toward lockout. Users with only a GitHub or Facebook login must first set a password through `/auth/forgot-password`.
- **What happens:** the Apple login is revoked at Apple, sessions, codes, roles and linked accounts are deleted, and personal data is emptied on the user row and in audit logs. The row itself stays, so your own tables can keep pointing to it. The email and social accounts can register again.
- **Your own data:** delete it in `IAuthEventHandler.OnUserDeletedAsync`. Columns you added to the user entity are not emptied by the package. An exception there is logged, and the account stays deleted.
- **Access tokens** of the user stop working at once, also in your own endpoints. The same goes for deactivated users.

Version 4.x logged refused token refreshes with an IP address but without the user, so those entries stay. `Auth:Audit:RetentionDays` removes them over time.

With several servers, an audit entry about the user that still waits in the memory of another server is stored a few seconds later with its data. Set `Auth:Audit:EnableBatchLogging` to `false` to avoid that.

### Audit Logging & Emergency Access

| Hierarchical Key | Flat / Env Key | Default | Description |
| :-- | :-- | :-- | :-- |
| `Auth:Audit:EnableBatchLogging` | `AUTH_AUDIT_BATCH_LOGGING` | `true` | Buffer audit events in a `Channel` and flush in batches |
| `Auth:Audit:BatchSize` | `AUTH_AUDIT_BATCH_SIZE` | `100` | Max entries per batch flush |
| `Auth:Audit:FlushIntervalSeconds` | `AUTH_AUDIT_FLUSH_INTERVAL_SECONDS` | `5` | Max seconds between flushes |
| `Auth:Audit:RetentionDays` | `AUTH_AUDIT_RETENTION_DAYS` | `0` | Delete audit entries older than this many days. `0` keeps them forever |
| `Auth:Audit:LogTokenRefresh` | `AUTH_AUDIT_LOG_TOKEN_REFRESH` | `true` | Set `false` to log only failed token refreshes. With daily users they fill most of the table |
| `Auth:EmergencyAccess:Enabled` | `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enables `X-Auth-Emergency` header middleware |
| `Auth:EmergencyAccess:Key` | `AUTH_EMERGENCY_ACCESS_KEY` | `null` | Plain key (hashed with SHA-256 automatically) |
| `Auth:EmergencyAccess:KeyHash` | `AUTH_EMERGENCY_ACCESS_KEY_HASH` | `null` | Base64 SHA-256 hash of key |
| `Auth:EmergencyAccess:AllowedIps` | `AUTH_EMERGENCY_ACCESS_ALLOWED_IPS` | `[]` | Comma-separated IP allow-list |

---

## API Endpoint Registry

### Authentication Endpoints (`/auth`)

| Method | Route | Auth | Request Body | Notes |
| :-- | :-- | :-- | :-- | :-- |
| `POST` | `/auth/register` | Anonymous* | `RegisterRequest` | *Blocked to non-SuperAdmin in `Restricted`/`Solo` presets |
| `POST` | `/auth/login` | Anonymous | `LoginRequest` | Supports email, username, or phone via `Identifier` |
| `POST` | `/auth/refresh` | Cookie / Body | `RefreshRequest` (optional) | Rotates refresh token and returns new access token |
| `POST` | `/auth/logout` | Cookie / Body | `RefreshRequest` (optional) | Revokes the session and clears the cookie |
| `POST` | `/auth/confirm-link` | Anonymous | `ConfirmLinkRequest` | `LinkToken` from the social login plus the account's `Password`. The token works once, for 10 minutes. Wrong passwords count toward lockout; 2FA users get `RequiresTwoFactor` and an `MfaToken` |
| `POST` | `/auth/change-password` | JWT | `ChangePasswordRequest` | Optionally revokes all other sessions. Wrong current passwords count toward lockout. Refused for accounts without a password: they set one through `/auth/forgot-password` |
| `PUT` | `/auth/profile` | JWT | `UpdateProfileRequest` | Updates `FullName`, `ProfilePhotoUrl`, `PhoneNumber` |
| `POST` | `/auth/unlink-social` | JWT | `UnlinkSocialRequest` | Unlinks a social provider account |
| `POST` | `/auth/mfa/setup` | JWT | None | Creates a TOTP secret. Refused when 2FA is already on |
| `POST` | `/auth/mfa/enable` | JWT | `MfaEnableRequest` | Turns 2FA on after a correct code for the new secret |
| `POST` | `/auth/mfa/disable` | JWT | `MfaDisableRequest` | Turns 2FA off with a current `Code`. Wrong codes count toward lockout |
| `POST` | `/auth/mfa/verify` | Anonymous | `MfaVerifyRequest` | Finishes a login that answered `RequiresTwoFactor`: `MfaToken` plus `Code`. The token lives 5 minutes and ends after 5 wrong codes, which also count toward lockout |
| `POST` | `/auth/device/login` | Anonymous | `DeviceTokenRequest` | Only mapped when `Auth:DeviceTrust:Enabled = true` |
| `POST` | `/auth/device/forget` | Anonymous | `DeviceTokenRequest` | Only mapped when `Auth:DeviceTrust:Enabled = true` |
| `POST` | `/auth/forgot-password` | Anonymous | `ForgotPasswordRequest` | Only mapped when `Auth:PasswordReset:Enabled = true` |
| `POST` | `/auth/verify-reset-code` | Anonymous | `VerifyResetCodeRequest` | Only mapped when `Auth:PasswordReset:Enabled = true` |
| `POST` | `/auth/reset-password` | Anonymous | `ResetPasswordRequest` | Only mapped when `Auth:PasswordReset:Enabled = true` |
| `POST` | `/auth/email/send-code` | JWT | None | Only mapped when `Auth:EmailConfirmation:Enabled = true` |
| `POST` | `/auth/email/confirm` | JWT | `ConfirmEmailRequest` | Only mapped when `Auth:EmailConfirmation:Enabled = true` |
| `GET` | `/auth/{provider}` | Anonymous | Query: `returnUrl` | Starts OAuth flow for enabled providers |
| `GET` | `/auth/{callbackPath}` | Anonymous | Query: `code`, `state` | Handles OAuth callback with one-time CSRF state (`POST` for Apple) |
| `POST` | `/auth/nonce` | Anonymous | None | Returns a one-time `Nonce` for Apple login in the app, valid for 10 minutes |
| `POST` | `/auth/google/token` | Anonymous | `GoogleTokenRequest` | Phone login. Same answers as `/auth/login`, including `LinkRequired` |
| `POST` | `/auth/apple/token` | Anonymous | `AppleTokenRequest` | Phone login. Same answers as `/auth/login`, including `LinkRequired` |
| `POST` | `/auth/link/google`, `/auth/link/apple` | JWT | Same as above | Links the provider to the logged-in user |

#### Mobile clients

Send the header `X-Auth-Client: mobile` with every request. The server then sets and reads no cookies, and `/auth/refresh` and `/auth/logout` take `{ RefreshToken }` from the body. Browsers keep the cookie, which still wins over the body.

#### Where the web callback sends the browser

| Result | Redirect |
| :-- | :-- |
| Logged in | `{returnUrl}` with the refresh cookie set |
| The email already has an account | `{returnUrl}?error=link_required&provider=Google#link_token=...&email=...` |
| 2FA is on | `{returnUrl}?error=mfa_required#mfa_token=...` |
| Failed | `{returnUrl}?error=login_failed`, `invalid_state`, `missing_code` or `social_auth_error` |

Read the values after `#`, then remove them from the address bar.

### Administration Endpoints (`/admin`)

All routes require authentication. `SuperAdmin` bypasses permission checks automatically.

| Method | Route | Request / Query | Summary |
| :-- | :-- | :-- | :-- |
| `GET` | `/admin/users` | `page`, `pageSize`, `search` | Paginated user list (`PagedResult<UserDto>`) |
| `PATCH` | `/admin/users/{id}/status` | `SetUserStatusRequest` | Activate / deactivate user |
| `DELETE` | `/admin/users/{id}` | None | Soft-delete user |
| `DELETE` | `/admin/users/{id}/mfa` | None | Turn off 2FA for a user who lost their phone (`Users.Write`). Only a SuperAdmin can do it for a SuperAdmin |
| `PATCH` | `/admin/users/{id}/roles` | `UserRolesRequest` | `Assign` or `Remove` role |
| `GET` | `/admin/roles` | None | List all roles |
| `POST` | `/admin/roles` | `CreateRoleRequest` | Create a role |
| `POST` | `/admin/roles/{roleId}/permissions/{permissionId}` | None | Assign permission to role |
| `DELETE` | `/admin/roles/{roleId}/permissions/{permissionId}` | None | Remove permission from role |
| `GET` | `/admin/permissions` | None | List permissions (skip via `mapPermissionListRoute: false`) |
| `POST` | `/admin/permissions` | `CreatePermissionRequest` | Create a permission |
| `GET` | `/admin/audit` | `userId`, `actionType`, `entityName`, `entityId`, `ipAddress`, `identifier`, `isSuccess`, `from`, `to`, `page`, `pageSize` | Filtered, paginated audit log query |

### Emergency Access Middleware

When `Auth:EmergencyAccess:Enabled` is `true`, send any request with header `X-Auth-Emergency: <key>` from an allowed IP. The middleware responds immediately with a short-lived (5 min) `SuperAdmin` JWT and logs a critical audit event.

---

## Authorization & Extension Points

### Dynamic Permission Policies

Built-in authorization policies: `SuperAdminOnly`, `AdminOrSuperAdmin`, `Authenticated`.

For fine-grained permissions:

```csharp
// Minimal API
app.MapPost("/orders/{id}/void", handler)
   .RequirePermission("orders.void");

// Controllers
[RequirePermission("orders.void")]
public IActionResult VoidOrder(Guid id) => Ok();
```

### Overriding Default Strategies

All core strategies are registered with `TryAddScoped`. Register your custom implementation **before** calling `AddAuthPackage`:

- `IPasswordHasher`
- `IRegistrationPolicy<TUser>`
- `IPermissionResolver`
- `IClaimsTransformer` (modify JWT claims before signing)
- `IUserClaimsEnricher`
- `ILockoutPolicy`
- `IAuditLogger`
- `IAuthEventHandler`
- `IAuthEmailTemplates` (subject and HTML of the emails)
- `IOneTimeTicketStore` (link tokens and 2FA login tokens)

### Running Several Servers

The permission cache, OAuth state, link tokens and 2FA login tokens use `IDistributedCache`, which is the memory of one server by default. With two or more servers, register a shared cache (e.g., Redis) **before** calling `AddAuthPackage`, otherwise logins that hit another server fail:

```csharp
builder.Services.AddStackExchangeRedisCache(opt => opt.Configuration = "localhost:6379");
builder.Services.AddAuthPackage<ApplicationUser, AppDbContext>(builder.Configuration);
```

---

## .NET 6 Support

Packages multi-target **`net6.0;net8.0;net10.0`**, and NuGet picks the right build for each project. `.NET 6` is end-of-life; prefer `.NET 10` for new projects.

Limitations on `net6.0`:

- **Rate limiting is unavailable** (introduced in ASP.NET Core 7). Setting `Auth:RateLimit:EnableRateLimiting = true` throws at startup. Leave it `false` and rate-limit `/auth` at your reverse proxy.
- Refresh cookies omit the `Partitioned` (CHIPS) attribute.
- Bulk token revocation and OTP attempt counting load and save rows instead of a single SQL `UPDATE`.
- `Zhmdff.Auth.Infrastructure.Design` is not available (`net8.0` and `net10.0` only).

---

## Upgrading to 5.0.0

- **Release it together with `@zhmdff/auth-react` 4.0.0.** Version 3.x cannot link accounts or finish 2FA with the new server.
- **`net10.0` target:** uses EF Core 10. Since EF Core 9, `Migrate()` stops with an error when the model has changes without a migration, so create the migration before starting the app.
- **2FA login needs proof of the password step.** `/auth/login`, `/auth/confirm-link` and social login answer `RequiresTwoFactor` with an `MfaToken` and no `User`. Send `{ MfaToken, Code }` to `/auth/mfa/verify`; `UserId` is gone.
- **Turning 2FA on** moved from `/auth/mfa/verify` to `/auth/mfa/enable` (needs login). `/auth/mfa/setup` refuses when 2FA is already on. `/auth/mfa/disable` turns it off with a code, and `DELETE /admin/users/{id}/mfa` without one.
- **Access tokens of deleted and deactivated users stop working at once.** This adds one small database query to every request with an access token. Tokens signed for a user ID that is not in the user table are refused.
- **`/auth/change-password` no longer sets a first password.** Users with only a social login use `/auth/forgot-password`, so `Auth:PasswordReset:Enabled` must be on. Before, a stolen access token was enough. Wrong current passwords now count toward lockout.
- **Social linking uses a server-side token.** `/auth/confirm-link` takes `{ LinkToken, Password }`. `/auth/link-social` is removed, and `ProviderUserId` is gone from requests, responses, redirects and new audit entries.
- **Registration returns a refresh token** and sets the refresh cookie, unless a logged-in caller creates the user. Errors no longer include database details.
- **`/auth/logout` also accepts the refresh token in the body.** Mobile clients send `X-Auth-Client: mobile` and get no cookies.
- **`ResendCooldownSeconds` now works.** It was ignored, so a second reset code within 60 seconds was sent. Now it is not, and the answer stays the same.
- **Migration:** new columns `Purpose` in `PasswordResetOtps`, and `ProviderRefreshToken` and `ProviderClientId` in `UserSocialAccounts`.
- **Apple login in the browser works.** The callback is `POST` now. The OAuth `state` no longer contains `+`, which GitHub, Facebook and Apple could return as a space and so fail the login with `invalid_state`.
- **Social emails are confirmed only when the provider verified them.** 4.x marked every social email as confirmed. If you offered GitHub or Facebook login, reset `EmailConfirmed` for those users, because a confirmed account without a password is now linked directly to a verified login with the same email:

  ```sql
  -- adjust table and column names to your schema
  UPDATE base_auth_user SET email_confirmed = false
  WHERE id IN (SELECT user_id FROM user_social_accounts WHERE provider IN ('GitHub', 'Facebook'));
  ```

- **`returnUrl` paths work on Linux.** There, `/auth/google?returnUrl=/dashboard` always ended at `Auth:FrontendUrl` without the path.
- **Linked accounts are loaded.** `User.SocialAccounts` is filled in login and refresh responses, `/auth/unlink-social` works, and users with only a social login can add a password through `/auth/forgot-password`.
- **`Solo` mode:** when only one of `Auth:SuperAdmin:Email` and `Auth:SuperAdmin:Username` was set, users without a value in the other field passed as SuperAdmin at login. An empty setting now matches nobody.
- **Own `IPasswordResetOtpRepository`:** `GetLatestValidByUserIdAsync`, `InvalidateAllForUserAsync` and `CountCreatedSinceAsync` take an `OtpPurpose` and must filter by it.
- **Own code:** `SocialLoginAsync` and `LinkSocialAccountAsync` take a `SocialUserInfo`, `VerifyTwoFactorAsync` takes the `MfaToken`, and `IAuthService` has new `EnableTwoFactorAsync` and `DisableTwoFactorAsync`. `IAdminService` has a new `DisableTwoFactorAsync`.
- **Account deletion:** `IAuthService` has a new `DeleteAccountAsync`, see [Account Deletion](#account-deletion). Own `IUserRepository`: implement `EraseAsync` and `IsActiveAsync`, and skip deleted users in `GetByEmailAsync`, `GetByUsernameAsync` and `GetByPhoneNumberAsync`.
- **Revoked refresh tokens are kept for 30 days.** 4.x deleted them at every start and once a day, so a stolen token used after that did not end the session.
- **Deactivating or deleting a user** through the admin API now also ends their sessions.
- **Own `IDeviceTrustTokenRepository` or `IAuditLogRepository`:** implement `DeleteExpiredChunkedAsync` and `DeleteOlderThanAsync`.
- **Soft-deleted users can register again** with the same email, username or phone. To block a person, deactivate the account instead of deleting it.
- **`Zhmdff.Auth.Infrastructure.Design`** now has the same version number as the other packages.
- **`Auth:Database:ExcludeSoftDeletedFromUniqueIndexes`** now also applies when you register the `DbContext` yourself. Before, it was ignored there and stayed `true`.

---

## Upgrading to 4.3.0

Security release. Update every project, first those with password reset or 2FA turned on. No migration is needed, and requests and responses keep their shape.

| Fixed | New behavior |
| :-- | :-- |
| `/auth/reset-password` accepted unlimited code guesses | Wrong codes count together with `/auth/verify-reset-code`, up to `MaxOtpVerifyAttempts`. At most 5 codes are sent per user in 24 hours |
| `/auth/mfa/verify` accepted unlimited guesses, and suspended or deleted users | Wrong codes count toward account lockout. A password login no longer clears the counter for 2FA users |
| `/auth/confirm-link` skipped lockout, 2FA and suspension, and revealed registered emails | Same checks as `/auth/login`. An unknown email and a wrong password get the same answer |
| The rate limit was one counter shared by all users | One counter per client IP and route |

Check in your project:

- **Own `IPasswordResetOtpRepository`:** implement `TryUseAttemptAsync` (must be atomic), `ReleaseAttemptAsync` and `CountCreatedSinceAsync`.
- **Social linking with 2FA:** `/auth/confirm-link` can now return `RequiresTwoFactor` without tokens. `ConfirmSocialLink` in `@zhmdff/auth-react` 3.9.1 calls `onSuccess` in that case too, so ask for the 2FA code before treating the user as logged in.
- **Rate limiting behind a proxy:** configure forwarded headers, see [Rate Limiting](#cookies-cors-security-headers--rate-limiting).

Known limit: account lockout counts are saved per request, so guesses sent in parallel can exceed the limit before the account locks. `/auth/mfa/verify` also still accepts a code without proof of the password step. Turn on rate limiting to slow both down.

---

## Security Checklist

- [ ] Use a cryptographically random `Auth:Jwt:SecretKey` (at least 32 characters).
- [ ] Keep `Auth:Cookie:Secure = true` and `Auth:Cookie:HttpOnly = true` in production.
- [ ] Explicitly configure `Auth:Cors:AllowedOrigins` (or your own `CorsPolicyName`) and keep `AllowAnyOrigin = false`.
- [ ] Turn on `Auth:RateLimit:EnableRateLimiting` (`net7.0+`), with forwarded headers configured when behind a proxy.
- [ ] Keep `Auth:EmergencyAccess:Enabled = false` unless needed, and restrict `AllowedIps`.
- [ ] Apply EF Core migrations properly rather than relying on ad-hoc schema creation in production.

---

## Links

- **Repository:** https://github.com/zhmdff/AuthPackage
- **Frontend Companion:** `@zhmdff/auth-react`
