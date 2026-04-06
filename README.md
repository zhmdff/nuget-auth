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
*   **Security Defaults**: HSTS, CSP, X-Frame-Options, and Rate Limiting included.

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
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);

var app = builder.Build();

// 3. Configure Middleware Pipeline (Order matters!)
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseAuthentication();
app.UseAuthorization();

// 4. Map Endpoints
app.MapAuthEndpoints<MyUser>(); // /auth/*
app.MapAdminEndpoints<MyUser>(); // /admin/*

app.Run();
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
    options.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"],
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

### Running Migrations
```bash
dotnet ef migrations add InitialAuth --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

## 🔑 Configuration Reference

The package uses **Environment-First configuration**. Values in `.env` or Environment Variables override `appsettings.json`.

| Category | Variable | Default | Description |
| :--- | :--- | :--- | :--- |
| **JWT** | `AUTH_JWT_SECRET` | - | **[REQUIRED]** 32+ char signing key. |
| | `AUTH_JWT_ISSUER` | - | **[REQUIRED]** Token issuer string. |
| | `AUTH_JWT_AUDIENCE` | - | **[REQUIRED]** Token audience string. |
| **DB** | `AUTH_DB_PROVIDER` | `mssql` | `postgres` or `mssql`. |
| | `AUTH_DB_CONNECTION_STRING` | - | **[REQUIRED]** Full connection string. |
| **Identity**| `AUTH_PROJECT_ID` | `""` | Unique ID for multi-project isolation. |
| | `AUTH_FRONTEND_URL` | `""` | Base URL for redirects and emails. |
| **Policy** | `AUTH_REGISTER_ALLOW_ANONYMOUS`| `true` | Allow public registration. |
| | `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum password length. |
| **Mail** | `AUTH_MAIL_PROVIDER` | `mailgun` | `mailgun`, `brevo`, `smtp`, or `gmail`. |
| **Admin** | `AUTH_SUPERADMIN_PASSWORD` | `zHmdff09!` | Initial password for 'zhmdff' user. |

> See `appsettings.example.json` or `env.example` for a complete list.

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

## 🌐 Social Login (Google OAuth)

### Configuration
To enable Google login, add these to your `appsettings.json` or Environment Variables:

```json
{
  "AUTH_GOOGLE_ENABLED": true,
  "AUTH_GOOGLE_CLIENT_ID": "your-client-id.apps.googleusercontent.com",
  "AUTH_GOOGLE_CLIENT_SECRET": "your-client-secret",
  "AUTH_GOOGLE_REDIRECT_URI": "https://your-api.com/auth/google/callback"
}
```

### 🆘 Troubleshooting: `redirect_uri_mismatch`
If you see this error, ensure:
1.  **Google Cloud Console**: The "Authorized redirect URIs" in your Google project matches **exactly** what is configured in `AUTH_GOOGLE_REDIRECT_URI`.
2.  **Trailing Slashes**: Google treats `http://localhost:5000` and `http://localhost:5000/` differently. Use exact matches.
3.  **Default Value**: If `AUTH_GOOGLE_REDIRECT_URI` is not set, the package defaults to `{AUTH_FRONTEND_URL}/auth/google/callback`. This usually fails in production if your backend and frontend are on different domains. **Always set `AUTH_GOOGLE_REDIRECT_URI` to your backend's absolute callback URL.**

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
*   **DI Resolution Failure**: If you disable features (like `AUTH_PASSWORD_RESET_ENABLED=false`), ensure you aren't manually injecting related interfaces (`IMailSender`) in your custom services.
*   **401 Unauthorized**: Ensure `app.UseAuthentication()` and `app.UseAuthorization()` are called **after** `app.UseAuthPackage()`.

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
