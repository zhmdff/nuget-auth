# Zhmdff.Auth Implementation Guide

This guide provides technical snippets and configuration examples for integrating **Zhmdff.Auth** into your ASP.NET Core application.

---

## 🚀 Installation

```bash
dotnet add package Zhmdff.Auth --version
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

# Password Policy
AUTH_PASSWORD_MIN_LENGTH=8
AUTH_PASSWORD_REQUIRE_UPPERCASE=true
AUTH_PASSWORD_REQUIRE_LOWERCASE=true
AUTH_PASSWORD_REQUIRE_DIGIT=true
AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR=false

# Bootstrapping (Admin)
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME=admin
AUTH_SUPERADMIN_PASSWORD=StrongPassword123!
AUTH_SUPERADMIN_EMAIL=admin@example.com

# Break-Glass
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=Emergency-Key-456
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
// Single using — covers AddAuthPackage, MapAuthEndpoints, AND MapAdminEndpoints
using AuthPackage.Web.Extensions;
using AuthPackage.Core.Entities;

var builder = WebApplication.CreateBuilder(args);

// Optional: Custom User Type (inherit from ApplicationUser)
public class MyUser : ApplicationUser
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

// Middleware order matters — keep this exact sequence
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseEmergencyAccess<MyUser>(); // optional: X-Auth-Emergency header
app.UseAuthentication();
app.UseAuthorization();

// Map endpoints
app.MapAuthEndpoints<MyUser>(); // /auth/*
app.MapAdminEndpoints();        // /admin/*  (no <TUser> needed)

app.Run();
```

> [!TIP]
> `MapAdminEndpoints()` and `MapAuthEndpoints<TUser>()` are both in `AuthPackage.Web.Extensions` since **v2.4.0**. A single `using AuthPackage.Web.Extensions;` is all you need.

---

## 3. Database & Migrations (MANDATORY)

Zhmdff.Auth does **not** bundle pre-built migrations. You must generate them in your own project so that EF Core can correctly map your `TUser` type to the database.

### Step 0: Install the EF Design Package (one-time)
The `dotnet ef` CLI requires this package to build the project at design time:
```bash
dotnet add package Microsoft.EntityFrameworkCore.Design
```
> [!IMPORTANT]
> Without this package, all `dotnet ef` commands will fail with cryptic errors like `Unable to create a 'DbContext' of type 'RuntimeType'`.

### Step 1: Install the Global EF Tool (one-time)
```bash
dotnet tool install --global dotnet-ef
```

### Step 2: Create a Migration Factory
Create a file named `AppDbContextFactory.cs` in your backend project root:
```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Factories;

// Replace "YourBackendAssemblyName" with the name of your backend .csproj (without .csproj)
public class AppDbContextFactory : BaseAuthDbContextFactory<ApplicationUser>
{
    public AppDbContextFactory() : base("AUTH_DB_CONNECTION_STRING", "YourBackendAssemblyName") { }
}
```

### Step 3: Generate Migrations
```bash
# IMPORTANT: Ensure your AUTH_DB_CONNECTION_STRING is present in appsettings.json
# or as an environment variable before running this.
dotnet ef migrations add InitialCreate --output-dir Migrations
dotnet ef database update
```

> [!WARNING]
> **Known EF CLI quirk — missing namespace in generated files**
>
> After `dotnet ef migrations add`, open `Migrations/xxxxxxxx_InitialCreate.Designer.cs`.
> If you see red squiggles under `ApplicationUser`, add this line at the top:
> ```csharp
> using AuthPackage.Core.Entities;
> ```
> This is a known EF tooling bug — the generator does not auto-add usings for types
> coming from referenced library packages.

### Step 4: Apply Migrations on Startup (Alternative)
Instead of `dotnet ef database update`, you can apply pending migrations automatically:
```csharp
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: true);
```
Use this in development only. For production, prefer running migrations explicitly as part of your deployment pipeline.

---

## 4. Database Context Bridge (Advanced)

## 4. Google OAuth Implementation

Zhmdff.Auth (v2.0.9+) supports Google OAuth. While the package handles the core logic, you must wire the external authentication scheme in your application.

### Step 1: Configuration
```env
AUTH_GOOGLE_ENABLED=true
AUTH_GOOGLE_CLIENT_ID=your-client-id
AUTH_GOOGLE_CLIENT_SECRET=your-client-secret
```

### Step 2: Register External Scheme
Register the Google handler and a temporary "External" cookie scheme to hold the profile data before the final session is established.

```csharp
builder.Services.AddAuthentication()
    .AddCookie("External", opt => {
        opt.Cookie.Name = "auth_social_temp";
        opt.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddGoogle(opt => {
        opt.ClientId     = builder.Configuration["AUTH_GOOGLE_CLIENT_ID"]!;
        opt.ClientSecret = builder.Configuration["AUTH_GOOGLE_CLIENT_SECRET"]!;
        opt.SignInScheme = "External";
        opt.CallbackPath = "/signin-google";
    });
```

### Step 3: Social Login Callback
Implement a callback endpoint to exchange the external principal for a system session.

```csharp
app.MapGet("/auth/google-callback", async (
    HttpContext context,
    IAuthService<User> authService,
    IOptions<AuthPackageOptions> opt) => 
{
    var result = await context.AuthenticateAsync("External");
    if (!result.Succeeded) return Results.Redirect("/login?error=failed");

    var email = result.Principal.FindFirstValue(ClaimTypes.Email);
    var sub   = result.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
    var name  = result.Principal.FindFirstValue(ClaimTypes.Name);

    await context.SignOutAsync("External");

    var authResult = await authService.SocialLoginAsync("Google", sub, email, name, new RequestMetadata(...));
    
    // Handle Refresh Token cookie manually if needed
    if (opt.Value.Cookie.UseCookies && authResult.RefreshToken != null) {
        context.Response.Cookies.Append(opt.Value.Cookie.CookieName, authResult.RefreshToken, new CookieOptions {
            HttpOnly = true,
            Secure = true, // or context.Request.IsHttps
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });
    }

    return Results.Redirect("/");
});
```

## 3. Customizing Claims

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

// In Program.cs:
builder.Services.AddScoped<IUserClaimsEnricher, TenantClaimsEnricher>();
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);
```

---

## 4. Managing Roles & Permissions (Admin API)

### Create a Role
```http
POST /admin/roles
Authorization: Bearer <JWT>
{
  "name": "Manager",
  "description": "Department manager role"
}
```

### Create a Permission
```http
POST /admin/permissions
{
  "name": "Reports.View",
  "description": "Allow viewing reports"
}
```

### Link Permission to Role
```http
POST /admin/roles/{roleId}/permissions/{permissionId}
```

### Assign Role to User
```http
PATCH /admin/users/{userId}/roles
{
  "roleId": "{roleId}",
  "action": "Assign"
}
```

> [!NOTE]
> The `action` field uses a typed enum: `"Assign"` or `"Remove"` (case-insensitive JSON serialization).

---

## 5. Multi-Role Support & Auth Responses

All auth endpoints return a strongly-typed `AuthResult` with a `UserDto` object. The package fully supports multiple roles per user.

### 5.1. Multi-Role Implementation
- **JWT**: Roles are included as repeated `http://schemas.microsoft.com/ws/2008/06/identity/claims/role` claims.
- **DTO**: The `UserDto` object contains a `Roles` property (List<string>).

### 5.2. Response Example
```csharp
// Login response
{
  "success": true,
  "accessToken": "eyJhbG...",
  "refreshToken": "base64...",
  "user": {
    "id": "guid",
    "userName": "john",
    "email": "john@example.com",
    "fullName": "John Doe",
    "isActive": true,
    "createdAt": "2026-01-01T00:00:00Z",
    "roles": ["Admin", "Manager"]
  },
  "roles": ["Admin", "Manager"],
  "permissions": ["Users.Read", "Reports.View"]
}
```

The `UserDto` type is available at `AuthPackage.Core.DTOs.UserDto` for deserialization.

### 5.3. Configuration: Multi-Role vs Single-Role
By default, the package operates in **Single-Role** mode. You can toggle this via environment variables or code.

- **Environment Variable**: `AUTH_ROLE_ALLOW_MULTIPLE=true`
- **Behavior (Single-Role - Default)**:
    - Assigning a new role via `AdminService` replaces all existing roles for that user.
    - Auth responses and JWTs will only contain the first role found in the database.
- **Behavior (Multi-Role)**:
    - Users can have multiple roles simultaneously.
    - `AdminService` allows adding new roles without removing existing ones.
    - JWTs include repeated `role` claims.

---

## 6. Client Integration (JavaScript/React)

### Login Example
```javascript
const login = async (identifier, password) => {
  const res = await fetch('/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ identifier, password })
  });
  
  const data = await res.json();
  if (data.accessToken) {
    localStorage.setItem('token', data.accessToken);
    // Refresh token is stored in HttpOnly cookie automatically
  }
};
```

### Role Assignment Example
```javascript
const assignRole = async (userId, roleId) => {
  await fetch(`/admin/users/${userId}/roles`, {
    method: 'PATCH',
    headers: {
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${token}`
    },
    body: JSON.stringify({ roleId, action: 'Assign' }) // "Assign" or "Remove"
  });
};
```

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
The package includes a built-in forgot-password flow powered by **Mailgun**.

### 1. Configure the environment
Set up your Mailgun credentials in your environment or `.env` file:
```env
AUTH_MAILGUN_DOMAIN=your-domain.com
AUTH_MAILGUN_API_KEY=key-xxxxxxxxxxxxxxxx
AUTH_MAILGUN_FROM=Auth Service <noreply@your-domain.com>
AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES=15
```

### 2. Integration
Users follow this two-step flow:
1. **Request Code**: User submits their email to `POST /auth/forgot-password`.
2. **Reset Password**: User receives a 6-digit code and submits it with their new password to `POST /auth/reset-password`.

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
| `CS1061: 'IServiceCollection' does not contain 'AddOpenApi'` | Framework Mismatch | Ensure your project targets `.NET 9.0` or use `net8.0` with compatible versions. |
| `MapAdminEndpoints not found` | Missing Namespace | Ensure you have `using AuthPackage.Web.Extensions;` at the top. |
| `Unable to create DbContext` | Circular Build/Missing Design | Ensure `Microsoft.EntityFrameworkCore.Design` is installed. Check the console for build errors. |
| `ApplicationUser not found` in Migrations | EF CLI Quirk | Manually add `using AuthPackage.Core.Entities;` to the `.Designer.cs` file. |
| `Mailgun warnings on startup` | Missing Config | Set `AUTH_MAILGUN_DOMAIN` and `AUTH_MAILGUN_API_KEY` to enable forgot-password features. |
| `CS1061: 'IServiceCollection' does not contain a definition for 'AddOpenApi'` | Project targets net8.0 but package targets net9.0. | Your project targets an older TFM than the package version. Use `<TargetFramework>net8.0</TargetFramework>` and `Zhmdff.Auth` v2.4.0+ which supports both. |
| `AUTH_DB_CONNECTION_STRING not found` at design time | The factory can't find your connection string. | Add it to `appsettings.json` or `appsettings.Development.json`. |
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

