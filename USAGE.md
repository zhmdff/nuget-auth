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

## 10. Google OAuth Integration (v2.0.5+)

To enable Google login, follow these steps:

1.  **Configure Environment Variables**:
    ```env
    AUTH_GOOGLE_ENABLED=true
    AUTH_GOOGLE_CLIENT_ID=your-client-id.apps.googleusercontent.com
    AUTH_GOOGLE_CLIENT_SECRET=your-client-secret
    ```

2.  **Usage**:
    The package automatically maps these endpoints when enabled:
    *   `GET /auth/google?returnUrl=/dashboard` - Initiates the Google login flow.
    *   `GET /auth/google-callback` - Handles the callback from Google.

    If successful, the backend will:
    *   Find or create a user by Google Email/Sub.
    *   Link to an existing account if the email matches.
    *   Return a standard `AuthResult` (identical to password login).
    *   Redirect to `returnUrl` if provided.

    > [!TIP]
    > You must register `https://your-api.com/auth/google-callback` as a valid **Redirect URI** in your Google Cloud Console.
