# 📦 Zhmdff.Auth — Master Documentation

**Version:** `3.4.0` | **Target Runtime:** `.NET 8` | **License:** MIT

Comprehensive authentication and identity management package for ASP.NET Core. Designed for high-performance, modularity, and seamless integration with modern frontend frameworks.

---

## 🏗 Architecture & Data Flow

### Component Map
| Namespace | Responsibility |
|:---|:---|
| `Zhmdff.Auth` | Minimal API Endpoints, Middleware, Service Registration. |
| `Zhmdff.Auth.Core` | Entities, DTOs, Interfaces, Domain Logic, Options. |
| `Zhmdff.Auth.Infrastructure` | EF Core Context, Repositories, Service Implementations, Social Providers. |

### Dependency Graph
```mermaid
graph TD
    Client[Web/Mobile Client] -->|HTTP Request| Middleware[Auth Middleware]
    Middleware -->|Route Matching| Endpoints[Minimal API Endpoints]
    Endpoints -->|Invoke| Facade[IAuthService / IAdminService]
    Facade -->|Logic| Services[Account/Token/Mfa/Reset Services]
    Services -->|Data Access| Repos[Repositories]
    Repos -->|EF Core| DB[(SQL Server / PostgreSQL)]
```

### DI Lifetimes & Scope Rules
| Service | Lifetime | Purpose |
|:---|:---|:---|
| `IAuthService<TUser>` | Scoped | Primary facade for all auth operations. |
| `IAdminService` | Scoped | Administrative user/role/permission management. |
| `IUnitOfWork<TUser>` | Scoped | Transactional boundary for database operations. |
| `ITokenGenerator` | Scoped | JWT and Refresh Token generation logic. |
| `IPasswordHasher` | Scoped | BCrypt-based secure password hashing. |
| `AuthPackageOptions` | Singleton | Centralized configuration state. |
| `TokenCleanupService` | Hosted | Background worker for expired token pruning. |

---

## 🌐 Global Rules & Conventions

| Category | Rule | Implementation |
|:---|:---|:---|
| **Error Format** | Consistent JSON response | `{ "Success": false, "ErrorMessage": "...", "Errors": { "Field": ["Error"] } }` |
| **Auth Flow** | JWT + Refresh Tokens | Short-lived JWT (Header), Long-lived Refresh Token (Cookie/Body). |
| **CORS & Cookies** | Secure Defaults | `HttpOnly`, `Secure`, `SameSite=Lax` (Env dependent). |
| **Naming** | PascalCase | Enforced JSON serialization for compatibility across ecosystems. |
| **Audit** | Automatic Logging | All sensitive actions (login, password change, admin ops) are audited. |

---

## ⚙️ Configuration Reference

### Configuration Tree & Environment Mapping
The package supports hierarchical `appsettings.json`, flat keys, and Environment Variables.

| AppSettings Key | Environment Variable | Default | Description |
|:---|:---|:---|:---|
| `Auth:Preset` | `AUTH_PRESET` | `Public` | `Public`, `Restricted`, or `Solo`. |
| `Auth:Jwt:SecretKey` | `AUTH_JWT_SECRET` | Required | Symmetric key for signing JWTs. |
| `Auth:Jwt:ExpiryMinutes`| `AUTH_JWT_EXP_MINUTES`| `60` | JWT validity duration. |
| `Auth:RefreshToken:ExpiryDays` | `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token validity. |
| `Auth:Database:Provider` | `AUTH_DB_PROVIDER` | `mssql` | `mssql` or `postgres`. |
| `Auth:Database:ConnectionString`| `AUTH_DB_CONNECTION_STRING`| Required | Connection string for EF Core. |
| `Auth:ProjectId` | `AUTH_PROJECT_ID` | Required | Unique ID embedded in JWT claims. |
| `Auth:EnvSecret` | `AUTH_ENV_SECRET` | Required | Internal secret for environment validation. |
| `Auth:EmergencyAccess:Enabled` | `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enable/Disable break-glass login. |
| `Auth:OAuth:Enabled` | `AUTH_OAUTH_ENABLED` | `false` | Master toggle for Social Logins. |

---

## 📡 Complete API Endpoint Registry

### Authentication Endpoints (`/auth`)
| Method | Route | Auth | Request | Response (200) |
|:---|:---|:---|:---|:---|
| POST | `/auth/register` | Optional | `RegisterRequest` | `AuthResult` |
| POST | `/auth/login` | None | `LoginRequest` | `AuthResult` |
| POST | `/auth/refresh` | Cookie | None | `AuthResult` |
| POST | `/auth/logout` | Cookie | None | `void` |
| POST | `/auth/mfa/setup` | JWT | None | `TwoFactorSetupResult` |
| POST | `/auth/mfa/verify` | None | `MfaVerifyRequest` | `AuthResult` |
| POST | `/auth/forgot-password`| None | `ForgotPasswordRequest` | `AuthResult` |
| POST | `/auth/reset-password` | None | `ResetPasswordRequest` | `AuthResult` |

### Administration Endpoints (`/admin`)
*All endpoints require `Admin` or `SuperAdmin` role.*

| Method | Route | Request | Summary |
|:---|:---|:---|:---|
| GET | `/admin/users` | Query: `page`, `pageSize`, `search` | List users with pagination. |
| PATCH | `/admin/users/{id}/status` | `SetUserStatusRequest` | Activate/Deactivate user. |
| DELETE | `/admin/users/{id}` | None | Soft delete a user. |
| PATCH | `/admin/users/{id}/roles` | `UserRolesRequest` | Assign/Remove roles. |
| GET | `/admin/roles` | None | List all available roles. |
| GET | `/admin/audit` | `AuditLogQuery` | Advanced audit trail filtering. |

---

## 🧩 Extension Points & Customization

### 1. Custom User Entity
Inherit from `BaseAuthUser` to add custom properties:
```csharp
public class MyUser : BaseAuthUser 
{
    public string CompanyName { get; set; }
}
```

### 2. Service Overrides
Replace default implementations by registering them after `AddAuthPackage`:
```csharp
services.AddScoped<IPasswordHasher, Argon2PasswordHasher>();
```

### 3. Permission Resolver
Customize how permissions are mapped to roles by implementing `IPermissionResolver`.

---

## 🚀 Setup Guide

### ASP.NET Core Integration
```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. Register Auth Services
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);

var app = builder.Build();

// 2. Map Endpoints
app.MapAuthEndpoints<MyUser>();
app.MapAdminEndpoints<MyUser>();

app.Run();
```

---

## 🤖 AI Agent Consumption Protocol

### Parsing Instructions
- **Endpoints**: Use the tables above for exact route templates and DTO mapping.
- **DTOs**: All DTOs are located in `Zhmdff.Auth.Core.DTOs`. Use strict PascalCase.
- **Config**: Prefer environment variables (`AUTH_*`) for automated container configuration.

### Recommended Prompt for Client Generation
> "Using the Zhmdff.Auth API registry, generate a TypeScript client using Axios that handles JWT storage in memory and Refresh Tokens in HttpOnly cookies. Include interfaces for RegisterRequest, LoginRequest, and AuthResult."

### Breaking Changes & Compatibility
- **v3.4.0**: Introduces `ProjectId` requirement in JWT claims.
- **Migration**: Ensure `AUTH_PROJECT_ID` is set in all environments to avoid `Unauthorized` errors on existing tokens.

---

## ⚠️ Audit Notes
- **Security**: Always set `Auth:Cookie:Secure` to `true` in production.
- **Performance**: Enable `Auth:Role:EnablePermissionCaching` for systems with high permission granularity.
- **Database**: Ensure `MigrationsAssembly` is set if running migrations from a separate CLI project.
