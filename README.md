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

*   **Access Presets**: Control instance access with **Public**, **Restricted**, or **Solo** modes.
*   **Multi-Identifier Login**: Authenticate via **Email**, **Username**, or **Phone Number**.
*   **Dynamic RBAC**: Create roles and permissions on-the-fly via Admin API.
*   **JWT Hardening**: Access tokens + rotating Refresh Tokens with family-level revocation.
*   **Social OAuth**: Generic provider system for **Google**, **GitHub**, **Facebook**, and **Apple**.
*   **Database Agnostic**: Support for **PostgreSQL** and **SQL Server** via configuration.
*   **Two-Factor Auth (TOTP)**: Built-in support for Authenticator apps.
*   **User Profiles**: Support for full names, **profile photos**, and custom properties.
*   **Emergency Access**: "Break-glass" system for SuperAdmin access via secure headers.
*   **Automated Audit Trail**: Async background logging of every action.

---

## 📦 Installation

```bash
dotnet add package Zhmdff.Auth --version 3.4.0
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

// 2. Custom DbContext (Required for Migrations)
public class AppDbContext : AuthDbContext<MyUser> {
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}

// 3. Register Services
builder.Services.AddAuthPackage<MyUser, AppDbContext>(builder.Configuration);

var app = builder.Build();

// 4. Configure Middleware Pipeline (Order matters!)
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery(); // Optional, UseAuthPackage already calls it but good to be explicit if you add your own routes

// 5. Map Endpoints
app.MapAuthEndpoints<MyUser>(); 
app.MapAdminEndpoints<MyUser>(); 

app.Run();
```

---

## 🛡 Security & CSRF

Zhmdff.Auth v3.5.0+ enforces strict CSRF protection:
1.  **Split Storage**: Access tokens are returned in the response body (for in-memory JS storage). Refresh tokens are set in **HttpOnly, Secure, Lax** cookies.
2.  **Antiforgery**: The backend automatically injects a JS-readable `XSRF-TOKEN` cookie.
3.  **Automatic Validation**: All state-changing endpoints (POST/PUT/DELETE) require the `X-CSRF-TOKEN` header. 
4.  **Frontend Support**: The `@zhmdff/auth-react` package handles these headers automatically via `apiFetch`.

---

## 🛠 Database Migrations

The `Microsoft.EntityFrameworkCore.Design` package is mandatory in your startup project for CLI tools.

```bash
dotnet add package Microsoft.EntityFrameworkCore.Design
```

To manage your schema:
```bash
dotnet ef migrations add Initial --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

## 🛠 Access Presets (`AUTH_PRESET`)

Controls the "Gatekeeping" logic of the entire application.

| Preset | Behavior |
| :--- | :--- |
| **`Public`** (Default) | Open for all. Anyone can register and login. |
| **`Restricted`** | Only the **SuperAdmin** can create users. Self-registration is blocked. |
| **`Solo`** | Registration disabled. **Strictly only the SuperAdmin** can log in. All other accounts are ignored. |

---

## 🔑 Configuration Reference

### Required Settings

| Category | Hierarchical Key | Flat / Env Key | Description |
| :--- | :--- | :--- | :--- |
| **Preset** | `Auth:Preset` | `AUTH_PRESET` | `Public`, `Restricted`, `Solo`. |
| **JWT** | `Auth:Jwt:SecretKey` | `AUTH_JWT_SECRET` | 32+ char signing key. |
| **DB** | `Auth:Database:Provider` | `AUTH_DB_PROVIDER` | `postgres` or `mssql`. |
| | `Auth:Database:ConnectionString` | `AUTH_DB_CONNECTION_STRING` | Full connection string. |
| **urls** | `Auth:FrontendUrl` | `AUTH_FRONTEND_URL` | Frontend base URL. |
| | `Auth:BackendUrl` | `AUTH_BACKEND_URL` | Backend base URL. |
| **Security** | `Auth:EnvSecret` | `AUTH_ENV_SECRET` | **Required**. Secret for environment verification. |
| **SuperAdmin**| `Auth:SuperAdmin:Email` | `AUTH_SUPERADMIN_EMAIL` | Required for Restricted/Solo presets or CreateIfNotExists=true. |
| **CORS** | `Auth:Cors:AllowedOrigins` | `AUTH_CORS_ALLOWED_ORIGINS` | Comma-separated list of origins. |
| | `Auth:Cors:AllowAnyOrigin` | `AUTH_CORS_ALLOW_ANY_ORIGIN` | `true` for wildcard (Dev only). |
| | `Auth:Cors:PolicyName` | `AUTH_CORS_POLICY_NAME` | Name of custom CORS policy. |

### Social Login

Social login requires the master toggle `AUTH_OAUTH_ENABLED=true`.

| Provider | Enabled Key | ClientId Key | ClientSecret Key |
| :--- | :--- | :--- | :--- |
| **Google** | `AUTH_GOOGLE_ENABLED` | `AUTH_GOOGLE_CLIENT_ID` | `AUTH_GOOGLE_CLIENT_SECRET` |

*(GitHub, Facebook, and Apple support planned for next major release)*

---

## 🛡 Audit Logging
In v3.3.0, audit logging is **asynchronous** and uses background scopes. This ensures the main request thread is never blocked by database writes, providing sub-millisecond logging latency.

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
