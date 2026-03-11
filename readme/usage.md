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
AUTH_MAIL_PROVIDER=mailgun # or brevo
# AUTH_BREVO_API_KEY="xkeysib-xxxxxxxxxxxxxxxx"
AUTH_MAILGUN_DOMAIN="your-domain.com"
AUTH_MAILGUN_API_KEY="key-xxxxxxxxxxxxxxxx"
AUTH_MAILGUN_FROM="Auth Service <noreply@your-domain.com>"
AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES=15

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
> Environment variables and `IConfiguration` keys use the same names. Environment variables take priority over values set in `appsettings.json`, and both are superseded by values set via the fluent API in your code.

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

## 3. Configuration Model & Precedence
Zhmdff.Auth uses a hybrid configuration model. Values are resolved in the following order (highest priority wins):
1.  **Fluent API**: Options set within the `AddAuthPackage` lambda.
2.  **Environment Variables**: OS-level variables (e.g., `AUTH_JWT_SECRET`).
3.  **`IConfiguration`**: Values from `appsettings.json` or other providers.

---

## 4. Custom User Types (Generic TUser)
The package is designed to work with any user class that inherits from `BaseAuthUser`. This allows you to add custom properties (like `TenantId` or `ProfilePictureUrl`) without modifying the core library.

When using a custom user type:
1.  Ensure it inherits from `BaseAuthUser`.
2.  Pass the type to `AddAuthPackage<TUser>`, `UseAuthPackage<TUser>`, and `MapAuthEndpoints<TUser>`.
3.  If you have a custom `DbContext`, it must inherit from `AuthDbContext<TUser>`.

---

## 5. Database & Migrations (MANDATORY)

Zhmdff.Auth does **not** bundle pre-built migrations. You must generate them in your own project.

### Step 0: Install the EF Design Package
```bash
dotnet add package Microsoft.EntityFrameworkCore.Design
```

> [!IMPORTANT]
> **Mandatory Step**: While the library includes EF Core references, the `Microsoft.EntityFrameworkCore.Design` package **MUST** be explicitly added to your **entry-point/startup project** (e.g., your Web API or Server project). Without this, the EF Core CLI tools will fail to generate migrations.

### Step 1: Create a Concrete DbContext
Because the EF Core CLI has difficulty resolving generic DbContexts across assemblies, you must create a concrete class in your project that inherits from `AuthDbContext<TUser>`:
```csharp
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

// Tip: If you named your model 'ApplicationUser', you may need to use an alias
// to avoid conflicts with the library's internal types.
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
    // Read your connection string and match the provider (UseSqlServer or UseNpgsql)
    options.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"],
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

### Step 3: Generate Migrations
```bash
dotnet ef migrations add InitialCreate --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

## 4. Google OAuth Implementation

Zhmdff.Auth supports Google OAuth out of the box.

### Step 1: Configuration
```env
AUTH_GOOGLE_ENABLED=true
AUTH_GOOGLE_CLIENT_ID="your-client-id"
AUTH_GOOGLE_CLIENT_SECRET="your-client-secret"
```

### Step 2: Register External Scheme (Handled by AddAuthPackage)
The `AddAuthPackage` method automatically registers the Google handler if it is enabled in the configuration.

---

## 5. Customizing Claims

To inject custom values into your JWT (e.g., a `TenantId`), you can implement the `IUserClaimsEnricher` interface.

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

The `/admin` endpoints allow you to manage users, roles, and permissions. These routes are protected by authorization policies that are defined during setup.

---

## 7. Input and Password Validation

Passwords are validated on both registration and password change. The default rules are:

| Rule | Default | ENV Variable |
| :--- | :--- | :--- |
| Minimum Length | 8 | `AUTH_PASSWORD_MIN_LENGTH` |
| Require Uppercase | Yes | `AUTH_PASSWORD_REQUIRE_UPPERCASE` |
| Require Lowercase | Yes | `AUTH_PASSWORD_REQUIRE_LOWERCASE` |
| Require Digit | Yes | `AUTH_PASSWORD_REQUIRE_DIGIT` |
| Require Special Char | No | `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` |

If validation fails, the API will return a descriptive error message:
```json
{
  "success": false,
  "errorMessage": "Password must be at least 8 characters."
}
```

**Recommendation**: Beyond password validation, it is crucial to implement robust input validation for all user-provided data (e.g., email formats, username constraints, length limits for names). The `InputValidator` handles DataAnnotations on DTOs, but you should consider extending it or using `FluentValidation` for complex business rules.

---

## 8. Running Tests

```bash
dotnet test
```

The test suite covers:
- `PasswordValidator` — all strength rules and edge cases
- `DefaultLockoutPolicy` — attempt counting, threshold locking, and reset
- `BCryptPasswordHasher` — hash generation, verification, and salt uniqueness
- `IdentifierHelper` — phone number detection and normalization

---

## 9. One-Click Verification System
A "one-click" test runner is provided to ensure your integration is working correctly.

### Running the Suite
1.  Navigate to the root directory.
2.  Run `.\run-tests.ps1`.
3.  The script will:
    -   Build the solution.
    -   Run all xUnit unit tests.
    -   Detect if your API is running (default `http://localhost:5000`).
    -   Execute the Python-based integration suite (Login, Register, Refresh, Logout).

See [README_TESTING.md](file:///c:/Projects/Auth/Packages/nuget/tests/README_TESTING.md) for more details.

---

### Logout
To log out, simply call `POST /auth/logout`. If you are using cookies, the server will clear the `auth_refresh` cookie automatically.

---

## 📧 Password Reset (OTP)
The package includes a built-in forgot-password flow. You can use **Mailgun** or **Brevo** to send the OTP emails. To disable this globally, set `AUTH_PASSWORD_RESET_ENABLED=false`.

### 1. Configure the environment
Set up your mail credentials in your environment or `.env` file:

**For Mailgun (Default):**
```env
AUTH_MAIL_PROVIDER=mailgun
AUTH_MAILGUN_DOMAIN="your-domain.com"
AUTH_MAILGUN_API_KEY="key-xxxxxxxxxxxxxxxx"
AUTH_MAILGUN_FROM="Auth Service <noreply@your-domain.com>"
AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES=15
```

**For Brevo:**
```env
AUTH_MAIL_PROVIDER=brevo
AUTH_BREVO_API_KEY="xkeysib-xxxxxxxxxxxxxxxxxxxxxxx"
AUTH_MAILGUN_FROM="Auth Service <noreply@your-domain.com>" # Still used as the from address
```

### 2. Integration
Users follow this two-step flow:
1.  **Request Code**: The user submits their email to `POST /auth/forgot-password`.
2.  **Reset Password**: The user receives a 6-digit code and submits it with their new password to `POST /auth/reset-password`.

### 3. Custom Mail Sender
If you prefer to use a different email service (e.g., SendGrid, SES, or a local SMTP server), you can override the default sender by registering your own implementation before calling `AddAuthPackage`:
```csharp
services.AddScoped<IMailSender, YourCustomSender>();
services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

---

## 🛠 Troubleshooting
| Issue | Cause | Resolution |
| :--- | :--- | :--- |
| `MapAdminEndpoints not found` | Missing Namespace | Ensure you have `using Zhmdff.Auth;` at the top of your `Program.cs`. |
| `Unable to create DbContext` | Circular Build or Missing Design Package | Ensure `Microsoft.EntityFrameworkCore.Design` is installed and you are using `--context AppDbContext` when running EF commands. |
| `Namespace Errors` | Missing `using` | Ensure `using Zhmdff.Auth;` is present in `Program.cs` and in your models. |
| `Mailgun warnings on startup` | Missing Configuration | Set `AUTH_MAILGUN_DOMAIN` and `AUTH_MAILGUN_API_KEY` to enable forgot-password features. |
| Migration Errors | The database user lacks `CREATE` permissions. | Grant the necessary permissions to the database user or run the migration as an admin. |
| `JWT Invalid` | `AUTH_JWT_ISSUER` and `AUTH_JWT_AUDIENCE` mismatch. | Ensure the values in your server configuration and your client match. |
| `429 Too Many Requests` | The rate limiter is active. | Slow down your requests or set `AUTH_RATELIMIT_ENABLED=false` for development environments. |
| `Password Rejected` | The password does not meet the policy requirements. | The default policy requires at least 8 characters, an uppercase letter, a lowercase letter, and a digit. |

---

## 11. Custom Strategies & Extensibility

Zhmdff.Auth is built for flexibility. You can override almost every core component by registering your own implementation **before** calling `AddAuthPackage`.

### Replaceable Strategies

| Interface | Default Implementation | Purpose |
| :--- | :--- | :--- |
| `IPasswordHasher` | `BCryptPasswordHasher` | The algorithm for hashing and verifying passwords. |
| `IAuditLogger` | `DefaultAuditLogger` | The mechanism for where and how audit logs are stored. |
| `ILockoutPolicy` | `DefaultLockoutPolicy` | The rules for account lockout (e.g., number of attempts, duration). |
| `IPermissionResolver` | `DefaultPermissionResolver` | The logic for checking user permissions and roles. |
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

### Database Connection Pooling
It is highly recommended to use connection pooling for production databases. EF Core handles this by default, but ensure your connection string includes pooling parameters (e.g., `Pooling=true;MinPoolSize=10;MaxPoolSize=100` for SQL Server).

### Isolation
Use the `AUTH_PROJECT_ID` to isolate JWTs between different environments or projects that share the same issuer.

