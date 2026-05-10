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
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: false);
app.UseAuthentication();
app.UseAuthorization();

// 4. Map Endpoints
app.MapAuthEndpoints<MyUser>(); 
app.MapAdminEndpoints<MyUser>(); 

app.Run();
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
| **URLs** | `Auth:FrontendUrl` | `AUTH_FRONTEND_URL` | Frontend base URL. |
| | `Auth:BackendUrl` | `AUTH_BACKEND_URL` | Backend base URL. |

### Social Login (v3.5.0+)

Social login requires the master toggle `AUTH_OAUTH_ENABLED=true`.

| Provider | Enabled Key | ClientId Key | ClientSecret Key |
| :--- | :--- | :--- | :--- |
| **Google** | `AUTH_GOOGLE_ENABLED` | `AUTH_GOOGLE_CLIENT_ID` | `AUTH_GOOGLE_CLIENT_SECRET` |
| **GitHub** | `AUTH_GITHUB_ENABLED` | `AUTH_GITHUB_CLIENT_ID` | `AUTH_GITHUB_CLIENT_SECRET` |
| **Facebook** | `AUTH_FACEBOOK_ENABLED` | `AUTH_FACEBOOK_CLIENT_ID` | `AUTH_FACEBOOK_CLIENT_SECRET` |
| **Apple** | `AUTH_APPLE_ENABLED` | `AUTH_APPLE_CLIENT_ID` | See below. |

**Apple OAuth** also requires: `AUTH_APPLE_TEAM_ID`, `AUTH_APPLE_KEY_ID`, `AUTH_APPLE_PRIVATE_KEY` (.p8 content).

---

## 🛡 Audit Logging
In v3.5.0, audit logging is **asynchronous** and uses background scopes. This ensures the main request thread is never blocked by database writes, providing sub-millisecond logging latency.

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
