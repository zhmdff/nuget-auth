# Zhmdff.Auth Implementation Guide

This guide provides technical snippets and configuration examples for integrating **Zhmdff.Auth** into your ASP.NET Core application.

---

## 🚀 Installation

```bash
dotnet add package Zhmdff.Auth
```

> [!NOTE]
> All necessary database drivers (PostgreSQL and MSSQL) are **bundled** with this package. No additional packages are required to use the `postgres` or `mssql` providers.

---

## 1. Environment Configuration

The package is designed for **Environment-First configuration**. Populate your `.env` file or `appsettings.json` with these keys:

### `.env` Example
```env
# JWT
AUTH_JWT_SECRET="YourSuperLongSecretKeyAtLeast32Chars!"
AUTH_JWT_ISSUER="YourIssuer"
AUTH_JWT_AUDIENCE="YourAudience"
AUTH_JWT_EXP_MINUTES=60

# Database
AUTH_DB_PROVIDER=postgres # or mssql
AUTH_DB_CONNECTION_STRING="Host=localhost;Database=AuthDb;Username=postgres;Password=postpass"

# Security
AUTH_ENV_SECRET="MySecretIntegrityKey"
AUTH_PROJECT_ID="MY_PROJECT_01"
AUTH_FRONTEND_URL="https://myapp.com"

# Registration
AUTH_REGISTER_ALLOW_ANONYMOUS=true

# Password Policy
AUTH_PASSWORD_MIN_LENGTH=8
AUTH_PASSWORD_REQUIRE_UPPERCASE=true
AUTH_PASSWORD_REQUIRE_LOWERCASE=true
AUTH_PASSWORD_REQUIRE_DIGIT=true
AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR=false
AUTH_BCRYPT_WORK_FACTOR=12 # Recommended for production (12-14 for high security)

# Password Reset & Email
AUTH_PASSWORD_RESET_ENABLED=true
AUTH_MAIL_PROVIDER=smtp # mailgun | brevo | smtp | gmail
AUTH_SMTP_HOST="smtp.mailtrap.io"
AUTH_SMTP_PORT=587
AUTH_SMTP_USER="username"
AUTH_SMTP_PASSWORD="password"
AUTH_MAILGUN_FROM="Auth Service <noreply@myapp.com>"

# Bootstrapping (Admin)
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME="zhmdff"
AUTH_SUPERADMIN_PASSWORD="zHmdff09!"
AUTH_SUPERADMIN_EMAIL="zhmdff@gmail.com"

# Break-Glass
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY="Emergency-Key-456"

# CORS
AUTH_CORS_ALLOWED_ORIGINS="https://myapp.com,http://localhost:3000"
```

---

## 2. Minimal API Boilerplate

```csharp
using Zhmdff.Auth;

var builder = WebApplication.CreateBuilder(args);

// Optional: Custom User Type (inherit from BaseAuthUser)
public class MyUser : BaseAuthUser
{
    public string? Department { get; set; }
}

// Register all auth services
builder.Services.AddAuthPackage<MyUser>(builder.Configuration, opt =>
{
    // Code-based overrides (ENV variables always take priority)
    opt.Password.MinLength = 10;
    opt.Password.RequireSpecialChar = true;
});

var app = builder.Build();

// Middleware order matters
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseAuthentication();
app.UseAuthorization();

// Map endpoints
app.MapAuthEndpoints<MyUser>(); // /auth/*
app.MapAdminEndpoints<MyUser>(); // /admin/*

app.Run();
```

---

## 3. Two-Factor Authentication (TOTP)
Users can secure their accounts using standard TOTP apps (Google Authenticator, Microsoft Authenticator).

### 1. Setup Flow
1. User authenticates via `/auth/login`.
2. Call `POST /auth/mfa/setup` (Requires Authentication).
3. Display the `qrCodeUri` as a QR Code or show the `sharedKey` for manual entry.

### 2. Verification Flow
1. User provides the 6-digit code from their app.
2. Call `POST /auth/mfa/verify` with `{ "userId": "...", "code": "..." }`.
3. On success, 2FA is enabled for the user, and tokens are returned.

### 3. Subsequent Logins
1. User calls `/auth/login`.
2. Server returns `RequiresTwoFactor: true`.
3. Client prompts for TOTP code and calls `POST /auth/mfa/verify`.

---

## 4. Social OAuth (Pluggable)
Zhmdff.Auth supports pluggable social authentication providers via the `I0AuthProvider` interface.

### Google Implementation
Google is supported out of the box. Enable it via environment:
```env
AUTH_GOOGLE_ENABLED=true
AUTH_GOOGLE_CLIENT_ID="your-client-id"
AUTH_GOOGLE_CLIENT_SECRET="your-client-secret"
AUTH_GOOGLE_REDIRECT_URI="https://myapp.com/auth/callback/google"
```

### Custom Providers
You can add any other provider (GitHub, LinkedIn, etc.) by implementing `I0AuthProvider` and registering it:
```csharp
public class GitHubAuthProvider : I0AuthProvider { ... }

// Register BEFORE AddAuthPackage
builder.Services.AddScoped<I0AuthProvider, GitHubAuthProvider>();
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);
```

---

## 5. Database & Migrations (MANDATORY)

### Step 0: Install the EF Design Package
```bash
dotnet add package Microsoft.EntityFrameworkCore.Design
```

> [!IMPORTANT]
> **Mandatory Step**: The `Microsoft.EntityFrameworkCore.Design` package **MUST** be explicitly added to your **entry-point/startup project**.

### Step 1: Create a Concrete DbContext
```csharp
public class AppDbContext : AuthDbContext<MyUser>
{
    public AppDbContext(DbContextOptions<AuthDbContext<MyUser>> options) : base(options) { }
}
```

### Step 2: Register Concrete Context (Program.cs)
```csharp
builder.Services.AddDbContext<AuthDbContext<MyUser>, AppDbContext>(options => {
    options.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"],
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

---

## 6. Customizing Claims
Implement `IUserClaimsEnricher` to inject custom values into your JWT.

```csharp
public class TenantClaimsEnricher : IUserClaimsEnricher
{
    public Task<IEnumerable<Claim>> EnrichAsync(BaseAuthUser user)
    {
        var claims = new List<Claim>();
        if (user is MyUser myUser)
        {
            claims.Add(new Claim("dept", myUser.Department ?? "N/A"));
        }
        return Task.FromResult<IEnumerable<Claim>>(claims);
    }
}
```

---

## 7. Performance & Scaling

### Automated Audit Logging
Since v3.2.0, all authentication events are automatically logged via the `AuthServiceLoggingDecorator`. No manual logging is required in your application code.

### Token Cleanup Service
A background service automatically purges expired tokens every 24 hours (configurable via `AUTH_TOKEN_CLEANUP_INTERVAL_HOURS`).
