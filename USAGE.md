# Zhmdff.Auth Implementation Guide (v2.0.0)

This guide provides technical snippets and configuration examples for integrating **Zhmdff.Auth** into your ASP.NET Core application.

---

## 🚀 Installation

```bash
dotnet add package Zhmdff.Auth --version 2.0.0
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
using AuthPackage.Web.Extensions;
using AuthPackage.Core.Entities;

var builder = WebApplication.CreateBuilder(args);

// Optional: Custom User Type
public class MyUser : ApplicationUser {
    public string? Department { get; set; }
}

// Registry (with optional code-based config)
builder.Services.AddAuthPackage<MyUser>(builder.Configuration, opt =>
{
    // Override password policy in code (optional, ENV takes priority)
    opt.Password.MinLength = 10;
    opt.Password.RequireSpecialChar = true;
});

var app = builder.Build();

// Configuration
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseEmergencyAccess<MyUser>(); // Header: X-Auth-Emergency
app.UseAuthentication();
app.UseAuthorization();

// Mapping
app.MapAuthEndpoints<MyUser>();
app.MapAdminEndpoints();

app.Run();
```

---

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

## 5. Strongly-Typed Auth Responses

All auth endpoints return a strongly-typed `AuthResult` with a `UserDto` object:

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
    "roles": ["Admin"]
  },
  "roles": ["Admin"],
  "permissions": ["Users.Read", "Reports.View"]
}
```

The `UserDto` type is available at `AuthPackage.Core.DTOs.UserDto` for deserialization.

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

## 9. Common Issues & Troubleshooting

*   **Migration Errors**: Ensure your DB User has `CREATE` permissions.
*   **JWT Invalid**: Check if `AUTH_JWT_ISSUER` and `AUTH_JWT_AUDIENCE` match between server and client.
*   **Rate Limited**: If you see `429 Too Many Requests`, ease up on the `login` or `register` calls.
*   **Env Missing**: Check console logs; the library prints exactly which ENV variable is missing on startup.
*   **Password Rejected**: Check password policy settings. Default requires 8+ chars with uppercase, lowercase, and digit.
*   **MSSQL Filtered Index Issues**: Ensure you are on v2.0.0+ which uses provider-aware index quoting.

---

## 10. Google OAuth Integration (v2.0.9+)

Google OAuth uses a standard redirect flow: browser → your backend → Google → backend callback → frontend.

### 10.1. Google Cloud Console Setup

1. Go to [console.cloud.google.com](https://console.cloud.google.com) → APIs & Services → Credentials.
2. Create or select an **OAuth 2.0 Client ID**.
3. Under **Authorized JavaScript origins**, add your backend URL:
   ```
   http://localhost:5072
   ```
4. Under **Authorized redirect URIs**, add:
   ```
   http://localhost:5072/signin-google
   ```
   > [!IMPORTANT]
   > The redirect URI must be `/signin-google` (not `/auth/google-callback`). This is the internal ASP.NET Core Google middleware callback path.

### 10.2. Environment Configuration

Add these keys to your `appsettings.Development.json` (or as environment variables):

```json
{
  "AUTH_GOOGLE_ENABLED": true,
  "AUTH_GOOGLE_CLIENT_ID": "your-client-id.apps.googleusercontent.com",
  "AUTH_GOOGLE_CLIENT_SECRET": "your-client-secret"
}
```

### 10.3. Program.cs Wiring

Due to DI resolution ordering, you must register the Google auth scheme **explicitly** after `AddAuthPackage`. Call `AddAuthentication()` again — ASP.NET Core returns the same builder instance, so it extends (not replaces) existing schemes:

```csharp
using AuthPackage.Web.Extensions;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;

// 1. Register the auth package as normal
builder.Services.AddAuthPackage<MyUser>(builder.Configuration, options =>
{
    // ... your config ...

    // Enable Google flag (required for SocialLoginAsync to be wired)
    options.Google.Enabled = true;
    options.Google.ClientId     = builder.Configuration["AUTH_GOOGLE_CLIENT_ID"] ?? "";
    options.Google.ClientSecret = builder.Configuration["AUTH_GOOGLE_CLIENT_SECRET"] ?? "";
});

// 2. Register Google scheme explicitly — this guarantees it is always wired
//    regardless of package flag evaluation order at startup
builder.Services.AddAuthentication()
    .AddCookie("External", opt =>
    {
        opt.Cookie.Name = "auth_social_temp";
        opt.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddGoogle(opt =>
    {
        opt.ClientId     = builder.Configuration["AUTH_GOOGLE_CLIENT_ID"]!;
        opt.ClientSecret = builder.Configuration["AUTH_GOOGLE_CLIENT_SECRET"]!;
        opt.SignInScheme = "External";      // temp cookie while callback processes
        opt.CallbackPath = "/signin-google"; // must match Google Cloud Console redirect URI
    });
```

### 10.4. Endpoints in Program.cs

Register the Google endpoints **directly in Program.cs** after `MapAuthEndpoints`. This bypasses any package-internal enable-flag gate:

```csharp
app.MapAuthEndpoints<MyUser>();
app.MapAdminEndpoints();

// Google OAuth endpoints
var googleGroup = app.MapGroup("/auth");

googleGroup.MapGet("/google", (string? returnUrl) =>
{
    var props = new AuthenticationProperties
    {
        RedirectUri = "/auth/google-callback"
                    + (!string.IsNullOrEmpty(returnUrl) ? "?returnUrl=" + returnUrl : "")
    };
    return Results.Challenge(props, new[] { "Google" });
}).AllowAnonymous();

googleGroup.MapGet("/google-callback", async (
    HttpContext context,
    IAuthService<MyUser> authService,
    IOptions<AuthPackageOptions> opt,
    string? returnUrl) =>
{
    var result = await context.AuthenticateAsync("External");
    if (!result.Succeeded)
        return Results.Redirect($"{returnUrl ?? "/"}?error=google_auth_failed");

    var email = result.Principal!.FindFirstValue(ClaimTypes.Email);
    var sub   = result.Principal!.FindFirstValue(ClaimTypes.NameIdentifier);
    var name  = result.Principal!.FindFirstValue(ClaimTypes.Name);

    if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(sub))
        return Results.Redirect($"{returnUrl ?? "/"}?error=missing_claims");

    await context.SignOutAsync("External"); // clear temp cookie

    var meta = new RequestMetadata(
        context.Connection.RemoteIpAddress?.ToString(),
        context.Request.Headers["User-Agent"].ToString());

    var authResult = await authService.SocialLoginAsync("Google", sub, email, name, meta);

    if (!authResult.Success)
        return Results.Redirect($"{returnUrl ?? "/"}?error=login_failed");

    // Write refresh token cookie
    if (opt.Value.Cookie.UseCookies && authResult.RefreshToken != null)
    {
        context.Response.Cookies.Append(opt.Value.Cookie.CookieName, authResult.RefreshToken, new CookieOptions
        {
            HttpOnly    = opt.Value.Cookie.HttpOnly,
            Secure      = opt.Value.Cookie.Secure,
            SameSite    = SameSiteMode.Lax,
            Expires     = DateTimeOffset.UtcNow.AddDays(opt.Value.RefreshToken.ExpiryDays),
            IsEssential = true
        });
    }

    // Redirect back to frontend — the frontend's AuthProvider will
    // auto-pick up the session via the /auth/refresh HttpOnly cookie call
    return Results.Redirect(returnUrl ?? "/");
}).AllowAnonymous();
```

### 10.5. How the flow works

```
Frontend button click
  → GET /auth/google?returnUrl=http://localhost:3000
  → Backend issues Challenge("Google") → Browser redirects to accounts.google.com
  → User consents → Google redirects to http://localhost:5072/signin-google
  → ASP.NET Core Google middleware authenticates → sets "External" cookie
  → Middleware redirects to /auth/google-callback?returnUrl=http://localhost:3000
  → Backend reads claims, calls SocialLoginAsync, sets refresh token cookie
  → Results.Redirect("http://localhost:3000")
  → Frontend AuthProvider calls /auth/refresh → gets access token → user is logged in
```

### 10.6. Troubleshooting

| Error | Cause | Fix |
| :--- | :--- | :--- |
| `404 on /auth/google` | Endpoints not registered | Register Google endpoints manually in Program.cs as shown above |
| `No handler for scheme 'Google'` | `AddGoogle()` not called | Add the explicit `AddAuthentication().AddGoogle(...)` block |
| `ERR_CONNECTION_REFUSED` | Backend not running | Start `dotnet run` before clicking the button |
| `redirect_uri_mismatch` | Google Console mismatch | Redirect URI in console must be `/signin-google`, not `/auth/google-callback` |
| `Missing claims from Google` | Google scope issue | Ensure `email` and `profile` scopes are enabled (they are by default) |
