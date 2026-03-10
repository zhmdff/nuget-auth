# Zhmdff.Auth Implementation Guide

This guide provides technical snippets and configuration examples for integrating **Zhmdff.Auth** into your ASP.NET Core application.

---

## 🚀 Installation

```bash
dotnet add package Zhmdff.Auth
```

> [!NOTE]
> All necessary database drivers (PostgreSQL and MSSQL) are **bundled** with this package. No additional packages are required to use `postgres` or `mssql` providers.

---

## 1. Environment Configuration

The package is designed for **Environment-First configuration**. Populate your `.env` or `appsettings.json` with these keys:

### `.env` Example
```env
# JWT
AUTH_JWT_SECRET=YourSuperLongSecretKeyAtLeast32Chars!
AUTH_JWT_ISSUER=YourIssuer
AUTH_JWT_AUDIENCE=YourAudience
AUTH_JWT_EXP_MINUTES=60

# Database
AUTH_DB_PROVIDER=postgres # or mssql
AUTH_DB_CONNECTION_STRING=Host=localhost;Database=AuthDb;Username=postgres;Password=postpass

# Security
AUTH_ENV_SECRET=MySecretIntegrityKey
AUTH_PROJECT_ID=MY_PROJECT_01
AUTH_FRONTEND_URL=https://myapp.com

# Registration
AUTH_REGISTER_ALLOW_ANONYMOUS=true

# Password Policy
AUTH_PASSWORD_MIN_LENGTH=8
AUTH_PASSWORD_REQUIRE_UPPERCASE=true
AUTH_PASSWORD_REQUIRE_LOWERCASE=true
AUTH_PASSWORD_REQUIRE_DIGIT=true
AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR=false

# Password Reset & Email
AUTH_PASSWORD_RESET_ENABLED=true
AUTH_MAIL_PROVIDER=mailgun # or brevo
# AUTH_BREVO_API_KEY=xkeysib-xxxxxxxxxxxxxxxx
AUTH_MAILGUN_DOMAIN=your-domain.com
AUTH_MAILGUN_API_KEY=key-xxxxxxxxxxxxxxxx
AUTH_MAILGUN_FROM=Auth Service <noreply@your-domain.com>
AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES=15

# Bootstrapping (Admin)
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME=zhmdff
AUTH_SUPERADMIN_PASSWORD=zHmdff09!
AUTH_SUPERADMIN_EMAIL=zhmdff@gmail.com

# Break-Glass
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=Emergency-Key-456

# CORS
AUTH_CORS_ALLOWED_ORIGINS=https://myapp.com,http://localhost:3000
```

### `appsettings.json` Example
```json
{
  "AUTH_JWT_SECRET": "YourSuperLongSecretKeyAtLeast32Chars!",
  "AUTH_JWT_ISSUER": "YourIssuer",
  "AUTH_JWT_AUDIENCE": "YourAudience",
  "AUTH_JWT_EXP_MINUTES": "60",
  "AUTH_DB_PROVIDER": "postgres",
  "AUTH_DB_CONNECTION_STRING": "Host=localhost;Database=AuthDb;Username=postgres;Password=postpass",
  "AUTH_ENV_SECRET": "MySecretIntegrityKey",
  "AUTH_PROJECT_ID": "MY_PROJECT_01",
  "AUTH_PASSWORD_MIN_LENGTH": "10",
  "AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR": "true"
}
```

> [!TIP]
> Environment variables and `IConfiguration` keys use the same names. ENV variables take priority over values set in code.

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
app.MapAdminEndpoints();        // /admin/*

app.Run();
```

---

## 3. Database & Migrations (MANDATORY)

Zhmdff.Auth does **not** bundle pre-built migrations. You must generate them in your own project.

### Step 0: Install the EF Design Package
```bash
dotnet add package Microsoft.EntityFrameworkCore.Design
```

### Step 1: Create a Concrete DbContext
Because EF Core CLI has difficulty resolving generic DbContexts across assemblies, you must create a concrete class in your project inheriting from `AuthDbContext<TUser>`:
```csharp
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

// Tip: If you named your model 'ApplicationUser', alias it 
// or name it 'AppUser' to avoid conflicts with Zhmdff.Auth.ApplicationUser.
using MyUser = YourNamespace.ApplicationUser;

public class AppDbContext : AuthDbContext<MyUser>
{
    public AppDbContext(DbContextOptions<AuthDbContext<MyUser>> options) : base(options) { }
}
```

### Step 2: Register Concrete Context (Program.cs)
Before calling `AddAuthPackage`, explicitly map the concrete context:
```csharp
builder.Services.AddDbContext<AuthDbContext<MyUser>, AppDbContext>(options => {
    // Read your connection string. Match the provider (UseSqlServer or UseNpgsql)
    options.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"], 
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

### Step 3: Generate Migrations
```bash
dotnet ef migrations add InitialCreate --context AppDbContext --output-dir Migrations
dotnet ef database update --context AppDbContext
```

---

## 4. Google OAuth Implementation

Zhmdff.Auth (v2.0.9+) supports Google OAuth. While the package handles the core logic, you must wire the external authentication scheme in your application.

### Step 1: Configuration
```env
AUTH_GOOGLE_ENABLED=true
AUTH_GOOGLE_CLIENT_ID=your-client-id
AUTH_GOOGLE_CLIENT_SECRET=your-client-secret
```

### Step 2: Register External Scheme (Handled by AddAuthPackage)
The `AddAuthPackage` method automatically registers the Google handler if enabled in configuration.

---

## 5. Customizing Claims

To inject custom values into your JWT (e.g., TenantId), implement `IUserClaimsEnricher`.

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

## 6. Managing Roles & Permissions (Admin API)

The `/admin` endpoints allow managing users, roles, and permissions. These routes are protected by authorization policies defined during setup.

---

## 7. Password Validation

Passwords are validated on both registration and password change. The default rules are:

| Rule | Default | ENV Variable |
| :--- | :--- | :--- |
| Minimum Length | 8 | `AUTH_PASSWORD_MIN_LENGTH` |
| Require Uppercase | Yes | `AUTH_PASSWORD_REQUIRE_UPPERCASE` |
| Require Lowercase | Yes | `AUTH_PASSWORD_REQUIRE_LOWERCASE` |
| Require Digit | Yes | `AUTH_PASSWORD_REQUIRE_DIGIT` |
| Require Special Char | No | `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` |

If validation fails, the API returns a descriptive error message:
```json
{
  "success": false,
  "errorMessage": "Password must be at least 8 characters."
}
```

---

## 8. Running Tests

```bash
dotnet test
```

The test suite covers:
- `PasswordValidator` — all strength rules and edge cases
- `DefaultLockoutPolicy` — attempt counting, threshold locking, reset
- `BCryptPasswordHasher` — hash generation, verification, salt uniqueness
- `IdentifierHelper` — phone number detection, normalization

---

### Logout
Simply call `POST /auth/logout`. If using cookies, the server will clear the `auth_refresh` cookie automatically.

---

## 📧 Password Reset (OTP)
The package includes a built-in forgot-password flow. You can use **Mailgun** or **Brevo** to send the OTP emails. Set `AUTH_PASSWORD_RESET_ENABLED=false` to disable this globally.

### 1. Configure the environment
Set up your mail credentials in your environment or `.env` file:

**For Mailgun (Default):**
```env
AUTH_MAIL_PROVIDER=mailgun
AUTH_MAILGUN_DOMAIN=your-domain.com
AUTH_MAILGUN_API_KEY=key-xxxxxxxxxxxxxxxx
AUTH_MAILGUN_FROM=Auth Service <noreply@your-domain.com>
AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES=15
```

**For Brevo:**
```env
AUTH_MAIL_PROVIDER=brevo
AUTH_BREVO_API_KEY=xkeysib-xxxxxxxxxxxxxxxxxxxxxxx
AUTH_MAILGUN_FROM=Auth Service <noreply@your-domain.com> # Still used as from address
```

### 2. Integration
Users follow this two-step flow:
1.  **Request Code**: User submits their email to `POST /auth/forgot-password`.
2.  **Reset Password**: User receives a 6-digit code and submits it with their new password to `POST /auth/reset-password`.

### 3. Custom Mail Sender
If you prefer SendGrid, SES, or SMTP, you can override the default sender by registering your own before calling `AddAuthPackage`:
```csharp
services.AddScoped<IMailSender, YourCustomSender>();
services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

---

## 🛠 Troubleshooting
| Issue | Cause | Resolution |
| :--- | :--- | :--- |
| `MapAdminEndpoints not found` | Missing Namespace | Ensure you have `using Zhmdff.Auth;` at the top. |
| `Unable to create DbContext` | Circular Build/Missing Design | Ensure `Microsoft.EntityFrameworkCore.Design` is installed and use `--context AppDbContext`. |
| `Namespace Errors` | Missing `using` | Ensure `using Zhmdff.Auth;` is present in `Program.cs` and your models. |
| `Mailgun warnings on startup` | Missing Config | Set `AUTH_MAILGUN_DOMAIN` and `AUTH_MAILGUN_API_KEY` to enable forgot-password features. |
| Migration Errors | DB user lacks `CREATE` permissions. | Grant permissions or run as admin. |
| `JWT Invalid` | `AUTH_JWT_ISSUER` and `AUTH_JWT_AUDIENCE` mismatch. | Ensure they match between server config and client. |
| `429 Too Many Requests` | Rate limiter is active. | Ease requests or set `AUTH_RATELIMIT_ENABLED=false` for dev. |
| `Password Rejected` | Password policy not met. | Default requires 8+ chars, uppercase, lowercase, digit. |

---

## 11. Custom Strategies & Extensibility

Zhmdff.Auth is built for flexibility. You can override almost every core component by registering your own implementation **before** calling `AddAuthPackage`.

### Replaceable Strategies

| Interface | Default Implementation | Purpose |
| :--- | :--- | :--- |
| `IPasswordHasher` | `BCryptPasswordHasher` | Algorithm for hashing/verifying passwords. |
| `IAuditLogger` | `DefaultAuditLogger` | Where and how audit logs are stored. |
| `ILockoutPolicy` | `DefaultLockoutPolicy` | Rules for account lockout (attempts/duration). |
| `IPermissionResolver` | `DefaultPermissionResolver` | Logic for checking user permissions/roles. |
| `IUserClaimsEnricher` | `DefaultUserClaimsEnricher` | Adds extra claims to the issued JWT. |

### Example: Custom Password Hasher (Argon2)
```csharp
builder.Services.AddScoped<IPasswordHasher, MyArgon2Hasher>();
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

---

## 12. Performance & Scaling

### Token Cleanup Service
The package includes a background hosted service that automatically purges expired refresh tokens from the database every 24 hours. No manual maintenance is required.

### Database Indexing
The package automatically applies filtered indexes (e.g., on `NormalizedEmail`) that are **provider-aware**. Whether you use PostgreSQL or SQL Server, the migration will generate the most efficient index syntax for that specific engine.

### Isolation
Use `AUTH_PROJECT_ID` to isolate JWTs between different environments or projects sharing the same issuer.

