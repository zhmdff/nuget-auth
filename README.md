# Zhmdff.Auth — Enterprise Authentication for ASP.NET Core 8

Zhmdff.Auth is a production-ready, modular authentication library that eliminates at least 40 hours of repetitive identity infrastructure coding. It provides a complete identity system with Dynamic RBAC, Audit Logging, TOTP 2FA, Social Login, and Enterprise-grade security out of the box.

---

## 🏗 Architecture Overview

```mermaid
graph TD
    Client[Web/Mobile Client] -->|HTTP/HTTPS| Web[Zhmdff.Auth]
    Web -->|Minimal APIs| Infrastructure[Zhmdff.Auth.Infrastructure]
    Infrastructure -->|Logic| Core[Zhmdff.Auth.Core]
    Infrastructure -->|EF Core| DB[(PostgreSQL / MSSQL)]
```

---

## 🚀 Key Features

*   **Multi-Identifier Login**: Authenticate via **Email**, **Username**, or **Phone Number**.
*   **Dynamic RBAC**: Create roles and permissions on-the-fly via Admin API.
*   **JWT Hardening**: Access tokens + rotating Refresh Tokens with family-level revocation.
*   **Database Agnostic**: Support for **PostgreSQL** and **SQL Server** via configuration.
*   **Two-Factor Auth (TOTP)**: Built-in support for Authenticator apps (Google, Microsoft, etc.).
*   **Pluggable Social OAuth**: First-class Google support + easy implementation for custom providers.
*   **Emergency Access**: "Break-glass" system for SuperAdmin access via secure headers.
*   **Automated Audit Trail**: Immutable logs of every authentication and administrative action.
*   **Security Defaults**: CSP, X-Frame-Options, X-Content-Type-Options, and optional Rate Limiting included.

---

## 📦 Installation

```bash
dotnet add package Zhmdff.Auth
dotnet add package Microsoft.EntityFrameworkCore.Design # Mandatory for migrations
```

---

## ⚙️ Quick Start

```csharp
using Zhmdff.Auth;

var builder = WebApplication.CreateBuilder(args);

// 1. Optional: Custom User Type
public class MyUser : BaseAuthUser {
    public string? Department { get; set; }
}

// 2. Register Services
// Note: FrontendUrl and BackendUrl are REQUIRED (or set via appsettings.json / env vars)
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);

var app = builder.Build();

// 3. Configure Middleware Pipeline (Order matters!)
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: false);
app.UseAuthentication();
app.UseAuthorization();

// 4. Map Endpoints
app.MapAuthEndpoints<MyUser>(); // /auth/*
app.MapAdminEndpoints<MyUser>(); // /admin/*

app.Run();
```

**Minimum `appsettings.json`:**
```json
{
  "Auth": {
    "Jwt": { "SecretKey": "your-32-char-minimum-secret-key", "Issuer": "my-app", "Audience": "my-app" },
    "Database": { "Provider": "mssql", "ConnectionString": "Server=..." },
    "EnvSecret": "some-secret",
    "FrontendUrl": "http://localhost:3000",
    "BackendUrl": "http://localhost:5000"
  }
}
```

---

## 🛠 Database & Migrations

### Mandatory Step: Concrete DbContext
To avoid ambiguity during EF Core CLI scans, you **must** define a concrete class in your project:

```csharp
public class AppDbContext : AuthDbContext<MyUser>
{
    public AppDbContext(DbContextOptions<AuthDbContext<MyUser>> options) : base(options) { }
}
```

### Registration (Program.cs)
```csharp
builder.Services.AddDbContext<AuthDbContext<MyUser>, AppDbContext>(options => {
    // Use hierarchical key from appsettings.json
    options.UseSqlServer(builder.Configuration["Auth:Database:ConnectionString"],
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
    // Or flat key (backwards compatible):
    // options.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"], ...);
});
```

### Running Migrations
```bash
dotnet ef migrations add InitialAuth --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

## 🔑 Configuration Reference

The package supports **three configuration styles** simultaneously, with this priority order:

```
1. Hierarchical appsettings.json  (e.g. "Auth:Jwt:SecretKey")   ← checked first
2. Flat appsettings.json          (e.g. "AUTH_JWT_SECRET")      ← fallback
3. Environment variables          (e.g. AUTH_JWT_SECRET)        ← last resort
```

This means you can use whichever style suits your project. Environment variables always override `appsettings.json` when `BindFromEnvironment` is called via `AddAuthPackage`.

### Style A — Hierarchical JSON (recommended for local development)

```json
{
  "Auth": {
    "Jwt": {
      "SecretKey": "your-32-char-secret-key",
      "Issuer": "your-issuer",
      "Audience": "your-audience"
    },
    "Database": {
      "Provider": "postgres",
      "ConnectionString": "Host=localhost;Database=authdb;..."
    },
    "RateLimit": {
      "PermitLimit": 20,
      "WindowSeconds": 60
    }
  }
}
```

### Style B — Flat JSON (legacy / backwards compatible)

```json
{
  "AUTH_JWT_SECRET": "your-32-char-secret-key",
  "AUTH_DB_PROVIDER": "postgres",
  "AUTH_DB_CONNECTION_STRING": "Host=localhost;..."
}
```

### Style C — Environment variables (Docker / K8s / CI)

```bash
AUTH_JWT_SECRET=your-32-char-secret-key
AUTH_DB_PROVIDER=postgres
AUTH_DB_CONNECTION_STRING=Host=localhost;...
```

### Complete Configuration Reference

> `appsettings.example.json` shows the full hierarchical format with all 70+ settings.
> `env.example` shows all environment variables.

#### Required Settings

| Category | Hierarchical Key | Flat / Env Key | Description |
| :--- | :--- | :--- | :--- |
| **JWT** | `Auth:Jwt:SecretKey` | `AUTH_JWT_SECRET` | 32+ char signing key. |
| | `Auth:Jwt:Issuer` | `AUTH_JWT_ISSUER` | Token issuer string. |
| | `Auth:Jwt:Audience` | `AUTH_JWT_AUDIENCE` | Token audience string. |
| **DB** | `Auth:Database:Provider` | `AUTH_DB_PROVIDER` | `postgres` or `mssql`. |
| | `Auth:Database:ConnectionString` | `AUTH_DB_CONNECTION_STRING` | Full connection string. |
| **Security** | `Auth:EnvSecret` | `AUTH_ENV_SECRET` | Secret for ENV verification. |
| **URLs** | `Auth:FrontendUrl` | `AUTH_FRONTEND_URL` | Frontend base URL for redirects, email links, CORS. |
| | `Auth:BackendUrl` | `AUTH_BACKEND_URL` | Backend base URL for OAuth callback construction. |

#### Optional Settings (with defaults)

| Category | Hierarchical Key | Flat / Env Key | Default | Description |
| :--- | :--- | :--- | :--- | :--- |
| **JWT** | `Auth:Jwt:ExpiryMinutes` | `AUTH_JWT_EXP_MINUTES` | `60` | Access token expiry in minutes. |
| **DB** | `Auth:Database:MigrationsAssembly` | `AUTH_DB_MIGRATIONS_ASSEMBLY` | - | Assembly name for EF migrations. |
| **Identity** | `Auth:ProjectId` | `AUTH_PROJECT_ID` | `""` | Unique ID for multi-project isolation. |
| **SuperAdmin** | `Auth:SuperAdmin:Username` | `AUTH_SUPERADMIN_USERNAME` | `zhmdff` | SuperAdmin username. |
| | `Auth:SuperAdmin:Email` | `AUTH_SUPERADMIN_EMAIL` | `zhmdff@gmail.com` | SuperAdmin email. |
| | `Auth:SuperAdmin:Password` | `AUTH_SUPERADMIN_PASSWORD` | `zHmdff09!` | Initial SuperAdmin password. |
| | `Auth:SuperAdmin:CreateIfNotExists` | `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS` | `true` | Auto-create SuperAdmin on startup. |
| **Emergency** | `Auth:EmergencyAccess:Enabled` | `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enable break-glass access. |
| | `Auth:EmergencyAccess:Key` | `AUTH_EMERGENCY_ACCESS_KEY` | - | Emergency key (required if enabled). |
| | `Auth:EmergencyAccess:TokenExpiryMinutes` | - | `5` | Emergency token TTL in minutes. |
| **Password** | `Auth:Password:MinLength` | `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum password length. |
| | `Auth:Password:RequireUppercase` | `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `true` | Require uppercase letter. |
| | `Auth:Password:RequireLowercase` | `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `true` | Require lowercase letter. |
| | `Auth:Password:RequireDigit` | `AUTH_PASSWORD_REQUIRE_DIGIT` | `true` | Require digit. |
| | `Auth:Password:RequireSpecialChar` | `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | Require special character. |
| | `Auth:Password:BcryptWorkFactor` | `AUTH_BCRYPT_WORK_FACTOR` | `11` | BCrypt work factor. |
| **Lockout** | `Auth:Lockout:MaxFailedAttempts` | `AUTH_LOCKOUT_MAX_ATTEMPTS` | `5` | Max failed login attempts before lockout. |
| | `Auth:Lockout:LockoutMinutes` | `AUTH_LOCKOUT_MINUTES` | `15` | Lockout duration in minutes. |
| **Rate Limit** | `Auth:RateLimit:EnableRateLimiting` | `AUTH_RATELIMIT_ENABLED` | `false` | Disabled by default. Applies only to `/auth` endpoints. |
| | `Auth:RateLimit:PermitLimit` | `AUTH_RATELIMIT_PERMIT_LIMIT` | `10` | Requests allowed per window. |
| | `Auth:RateLimit:WindowSeconds` | `AUTH_RATELIMIT_WINDOW_SECONDS` | `60` | Rate limit window in seconds. |
| | `Auth:RateLimit:QueueLimit` | `AUTH_RATELIMIT_QUEUE_LIMIT` | `0` | Max queued requests. |
| **Audit** | `Auth:Audit:EnableAuditLogging` | - | `true` | Enable/disable the audit trail. |
| **Google OAuth** | `Auth:Google:Enabled` | `AUTH_GOOGLE_ENABLED` | `false` | Enable Google OAuth. |
| | `Auth:Google:ClientId` | `AUTH_GOOGLE_CLIENT_ID` | - | Google OAuth client ID. |
| | `Auth:Google:ClientSecret` | `AUTH_GOOGLE_CLIENT_SECRET` | - | Google OAuth client secret. |
| | `Auth:Google:RedirectUri` | `AUTH_GOOGLE_REDIRECT_URI` | `BackendUrl + /auth/google/callback` | Backend callback URL. Optional if `BackendUrl` is set. |
| **Role** | `Auth:Role:AllowMultipleRoles` | `AUTH_ROLE_ALLOW_MULTIPLE` | `false` | Allow users to have multiple roles. |
| | `Auth:Role:EnablePermissionCaching` | `AUTH_PERMISSION_CACHING_ENABLED` | `false` | Cache user permissions in memory. |
| **Security Headers** | `Auth:SecurityHeaders:Enable` | `AUTH_SECURITY_HEADERS_ENABLED` | `true` | Inject security headers into every response. |
| | `Auth:SecurityHeaders:ContentSecurityPolicy` | `AUTH_SECURITY_HEADERS_CSP` | `default-src 'self'` | CSP header value. |
| **Password Reset** | `Auth:PasswordReset:Enabled` | `AUTH_PASSWORD_RESET_ENABLED` | `true` | Enable forgot/reset password flow. |
| | `Auth:PasswordReset:MailProvider` | `AUTH_MAIL_PROVIDER` | `mailgun` | `mailgun`, `brevo`, `smtp`, `gmail`. |
| | `Auth:PasswordReset:OtpExpiryMinutes` | `AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES` | `10` | OTP validity window. |
| | `Auth:PasswordReset:BrevoApiKey` | `AUTH_BREVO_API_KEY` | - | Brevo API key. **Only required when MailProvider=brevo**. |
| | `Auth:PasswordReset:MailgunDomain` | `AUTH_MAILGUN_DOMAIN` | - | Mailgun domain. **Only required when MailProvider=mailgun**. |
| | `Auth:PasswordReset:MailgunApiKey` | `AUTH_MAILGUN_API_KEY` | - | Mailgun API key. **Only required when MailProvider=mailgun**. |
| | `Auth:PasswordReset:Smtp:Host` | `AUTH_SMTP_HOST` | - | SMTP host. |
| | `Auth:PasswordReset:Smtp:Port` | `AUTH_SMTP_PORT` | `587` | SMTP port. |
| | `Auth:PasswordReset:Smtp:Username` | `AUTH_SMTP_USER` | - | SMTP username. |
| | `Auth:PasswordReset:Smtp:Password` | `AUTH_SMTP_PASSWORD` | - | SMTP password. |
| | `Auth:PasswordReset:Smtp:UseSsl` | `AUTH_SMTP_USE_SSL` | `true` | Use SSL for SMTP. |
| **Registration** | `Auth:Register:AllowAnonymous` | `AUTH_REGISTER_ALLOW_ANONYMOUS` | `true` | Allow public registration. |
| **Refresh Token** | `Auth:RefreshToken:ExpiryDays` | `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token expiry in days. |
| | `Auth:RefreshToken:RotateTokens` | - | `true` | Rotate refresh tokens on each use. |
| | `Auth:RefreshToken:TokenCleanupIntervalHours` | `AUTH_TOKEN_CLEANUP_INTERVAL_HOURS` | `24` | Expired token cleanup interval. |
| **CORS** | `Auth:Cors:PolicyName` | `AUTH_CORS_POLICY_NAME` | - | Name of **your** CORS policy. Package uses it, doesn't register one. |
| | `Auth:Cors:AllowedOrigins` | `AUTH_CORS_ALLOWED_ORIGINS` | `FrontendUrl` | Fallback only — used when `PolicyName` is empty. |
| | `Auth:Cors:AllowAnyOrigin` | `AUTH_CORS_ALLOW_ANY_ORIGIN` | `false` | Fallback only — DANGEROUS for prod. |
| **Cookie** | `Auth:Cookie:UseCookies` | - | `true` | Enable/disable refresh token cookies. |
| | `Auth:Cookie:CookieName` | `AUTH_COOKIE_NAME` | `auth_refresh` | Refresh token cookie name. |
| | `Auth:Cookie:HttpOnly` | `AUTH_COOKIE_HTTP_ONLY` | `true` | HttpOnly flag on cookie. |
| | `Auth:Cookie:Secure` | `AUTH_COOKIE_SECURE` | `true` | Secure flag on cookie. |
| | `Auth:Cookie:SameSite` | `AUTH_COOKIE_SAME_SITE` | `Lax` (Dev) / `None` (Prod) | SameSite policy. |

---

## 🔐 API Reference Summary

### Auth Endpoints (`/auth`)
*   `POST /auth/register`: Create a new account.
*   `POST /auth/login`: Authenticate and receive tokens.
*   `POST /auth/refresh`: Refresh expired Access Token.
*   `POST /auth/logout`: Revoke session and clear cookies.
*   `POST /auth/mfa/setup`: Start TOTP 2FA setup.
*   `POST /auth/mfa/verify`: Verify 2FA code.
*   `POST /auth/forgot-password` / `POST /auth/reset-password`: OTP-based reset flow.
*   `GET /auth/google`: Initiate Social Login.

### Admin Endpoints (`/admin`)
*   `GET /admin/users`: List/Search users.
*   `POST /admin/users/{id}/status`: Enable/Disable accounts.
*   `PATCH /admin/users/{id}/roles`: Manage user roles.
*   `GET /admin/audit`: Query system audit logs.

---

## 🛡 Rate Limiting

The package includes a **scoped** rate limiter that applies **only to `/auth` endpoints** (register, login, refresh, forgot-password, etc.). It does **NOT** affect:

- `/admin/*` endpoints
- Any endpoints defined outside this package
- Health checks, static files, or other middleware

### Why disabled by default?

Many applications already have global rate limiting (e.g. AspNetCoreRateLimit, API gateway rules, cloud WAF). Enabling this by default could conflict with your existing pipeline.

### When to enable it

| Scenario | Recommendation |
|---|---|
| No other rate limiting in your app | **Enable it** — protects auth endpoints from brute force |
| You have global rate limiting | **Leave disabled** — your global rules already cover `/auth` |
| You use a cloud WAF (Cloudflare, AWS WAF) | **Leave disabled** — WAF handles this at the edge |

### How to enable

```json
{
  "Auth": {
    "RateLimit": {
      "EnableRateLimiting": true,
      "PermitLimit": 10,
      "WindowSeconds": 60
    }
  }
}
```

Or via environment variable:
```bash
AUTH_RATELIMIT_ENABLED=true
AUTH_RATELIMIT_PERMIT_LIMIT=10
AUTH_RATELIMIT_WINDOW_SECONDS=60
```

---

## 🌐 CORS

The package does **NOT** register its own CORS policy. Instead, it uses **your** policy. This prevents conflicts when your app already has CORS configured.

### Recommended: Consumer-owned CORS (you own the policy, package uses it)

```csharp
// Consumer's Program.cs — you configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("MyApp", p => p
        .WithOrigins("https://myapp.com")
        .AllowCredentials()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

// Tell the auth package to use your policy
builder.Services.AddAuthPackage<MyUser>(builder.Configuration, opt =>
{
    opt.CorsPolicyName = "MyApp";  // package calls app.UseCors("MyApp")
});
```

### Fallback: Package inline CORS (no named policy)

If you don't want to register a named CORS policy, the package creates a simple inline one as a fallback:

```json
{
  "Auth": {
    "Cors": {
      "AllowedOrigins": [ "https://myapp.com" ]
    }
  }
}
```

Or via environment variable:
```bash
AUTH_CORS_ALLOWED_ORIGINS=https://myapp.com
```

### CORS Priority

```
1. Cors.PolicyName is set         → app.UseCors(policyName)      ← uses YOUR policy
2. Cors.AllowAnyOrigin is true    → app.UseCors(AllowAnyOrigin)  ← fallback (dangerous)
3. Cors.AllowedOrigins has values  → app.UseCors(WithOrigins)     ← fallback
4. FrontendUrl is set              → app.UseCors(WithOrigins(FrontendUrl)) ← default
5. Nothing configured              → CORS middleware is skipped
```

> **Important:** Your CORS policy must include `.AllowCredentials()` for the auth cookies to work correctly.

---

## 🌐 Social Login (Google OAuth)

### OAuth Flow

```
User → GET /auth/google → Google login → Google redirects to backend
→ Backend /auth/google/callback → Authenticates user → Redirects to FrontendUrl
```

The Google OAuth callback **always** goes to the backend's `/auth/google/callback`. After successful authentication, the backend redirects the user to your `FrontendUrl` with auth tokens in cookies.

### Configuration

To enable Google login, add these to your `appsettings.json` (hierarchical or flat) or Environment Variables:

**Hierarchical (recommended):**
```json
{
  "Auth": {
    "BackendUrl": "https://api.example.com",
    "FrontendUrl": "https://myapp.com",
    "Google": {
      "Enabled": true,
      "ClientId": "your-client-id.apps.googleusercontent.com",
      "ClientSecret": "your-client-secret"
    }
  }
}
```

With this setup, the redirect URI auto-constructs to `https://api.example.com/auth/google/callback`.

**Or set RedirectUri explicitly:**
```json
{
  "Auth": {
    "FrontendUrl": "https://myapp.com",
    "Google": {
      "Enabled": true,
      "ClientId": "your-client-id.apps.googleusercontent.com",
      "ClientSecret": "your-client-secret",
      "RedirectUri": "https://api.example.com/auth/google/callback"
    }
  }
}
```

When `RedirectUri` is set, `BackendUrl` is not needed for OAuth.

**Flat / Env Vars (legacy):**
```
AUTH_FRONTEND_URL=https://myapp.com
AUTH_BACKEND_URL=https://api.example.com
AUTH_GOOGLE_ENABLED=true
AUTH_GOOGLE_CLIENT_ID=your-client-id.apps.googleusercontent.com
AUTH_GOOGLE_CLIENT_SECRET=your-client-secret
```

### 🆘 Troubleshooting: `redirect_uri_mismatch`
If you see this error, ensure:
1.  **Google Cloud Console**: The "Authorized redirect URIs" in your Google project matches **exactly** what is configured. If you set `BackendUrl`, the URI is `{BackendUrl}/auth/google/callback`. If you set `RedirectUri` explicitly, use that exact value.
2.  **Trailing Slashes**: Google treats `http://localhost:5000` and `http://localhost:5000/` differently. Use exact matches.
3.  **Missing BackendUrl**: If you don't set `AUTH_BACKEND_URL` or `AUTH_GOOGLE_REDIRECT_URI`, the package throws a startup error. You must provide at least one.

---

## 🎨 Frontend Integration

### Token Strategy
1.  **Access Token**: Returned in JSON body (`accessToken`). Store in **Memory** (Variable/State).
2.  **Refresh Token**: Set as **HttpOnly, Secure, SameSite=Strict** cookie (`auth_refresh`).

### Automatic Default (SameSite)
Since v3.2.1, `SameSite` defaults to **Lax** in `Development` and **None** in other environments (unless overridden) to simplify local development while maintaining production security.

---

## 🆘 Troubleshooting & Common Issues

*   **CS0104 Ambiguous Reference**: If you name your user class `ApplicationUser`, it may collide with the internal one. Use a different name like `MyUser` or alias the namespace.
*   **CS0121 Ambiguous Call**: If `MapAdminEndpoints` fails, use the generic version: `app.MapAdminEndpoints<MyUser>()`.
*   **DI Resolution Failure**: If you disable features (e.g. `Auth:PasswordReset:Enabled` = `false` / `AUTH_PASSWORD_RESET_ENABLED=false`), ensure you aren't manually injecting related interfaces (`IMailSender`) in your custom services.
*   **401 Unauthorized**: Ensure `app.UseAuthentication()` and `app.UseAuthorization()` are called **after** `app.UseAuthPackage()`.
*   **Config not being read**: The package checks three sources in order: `Auth:X:Y` → `AUTH_X_Y` → env var. If a value isn't picked up, verify the key exists in at least one source. Hierarchical keys use `:` separators (e.g. `Auth:Jwt:SecretKey`).

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
