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

# Bootstrapping (Admin)
AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true
AUTH_SUPERADMIN_USERNAME=admin
AUTH_SUPERADMIN_PASSWORD=StrongPassword123!
AUTH_SUPERADMIN_EMAIL=admin@example.com

# Break-Glass
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=Emergency-Key-456
```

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

// Registry
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);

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
  "action": "assign"
}
```

---

## 5. Client Integration (JavaScript/React)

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

---

## 6. Common Issues & Troubleshooting

*   **Migration Errors**: Ensure your DB User has `CREATE` permissions.
*   **JWT Invalid**: Check if `AUTH_JWT_ISSUER` and `AUTH_JWT_AUDIENCE` match between server and client.
*   **Rate Limited**: If you see `429 Too Many Requests`, ease up on the `login` or `register` calls.
*   **Env Missing**: Check console logs; the library prints exactly which ENV variable is missing on startup.
