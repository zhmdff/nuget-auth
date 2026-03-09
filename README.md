# Zhmdff.Auth — Enterprise Authentication for ASP.NET Core 8

Zhmdff.Auth is a production-ready, modular authentication library that eliminates at least 40 hours of repetitive identity infrastructure coding. It provides a complete identity system with Dynamic RBAC, Audit Logging, and Enterprise-grade security out of the box.

---

## 🏗 Architecture Overview

```mermaid
graph TD
    Client[Web/Mobile Client] -->|HTTP/HTTPS| Web[AuthPackage.Web]
    Web -->|Minimal APIs| Admin[AuthPackage.AdminAPI]
    Web -->|Extensions| Core[AuthPackage.Core]
    Admin -->|Management| Infrastructure[AuthPackage.Infrastructure]
    Infrastructure -->|EF Core| DB[(PostgreSQL / MSSQL)]
```

---

## 📚 Documentation

Detailed guides for every aspect of the package:

*   📖 **[Implementation Guide](readme/usage.md)**: Manual setup, custom user types, and social login.
*   🔐 **[API Reference](readme/endpoints.md)**: Full list of `/auth` and `/admin` endpoints.
*   🎨 **[Frontend Integration](readme/frontend-rules.md)**: Token management and flow patterns.
*   🤫 **[Secrets & Config](readme/secrets.md)**: Complete environment variable reference.

---

## 🚀 High-Level Capabilities

*   **Multi-Identifier Login**: Authenticate via **Email**, **Username**, or **Phone Number** seamlessly.
*   **Dynamic RBAC**: Create roles and permissions on-the-fly via Admin API.
*   **JWT Hardening**: Access tokens + rotating Refresh Tokens with family-level revocation.
*   **Database Agnostic**: Switch between **PostgreSQL** and **SQL Server** via environment variables.
*   **Google OAuth**: First-class social login via Google (v2.0.9+).
*   **Emergency Access**: "Break-glass" system for SuperAdmin access via secure headers.
*   **Audit Trail**: Immutable logs of every action, registration to permission changes.
*   **Strongly-Typed Responses**: All auth responses use `UserDto` for type safety.

---

## 📦 Installation

```bash
dotnet add package Zhmdff.Auth
```

> [!TIP]
> **Zero Extra Dependencies**: This package automatically bundles the required EF Core drivers for both **PostgreSQL** (`Npgsql`) and **SQL Server** (`Microsoft.Data.SqlClient`).

---

## ⚙️ Quick Start

```csharp
using AuthPackage.Web.Extensions; // ← single using for ALL endpoints
using AuthPackage.Core.Entities;

var builder = WebApplication.CreateBuilder(args);

// 1. Register Services
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);

var app = builder.Build();

// 2. Configure Middleware Pipeline
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: true);
app.UseAuthentication();
app.UseAuthorization();

// 3. Map Endpoints
app.MapAuthEndpoints<ApplicationUser>(); // /auth/*
app.MapAdminEndpoints();                 // /admin/*

app.Run();
```

---

## 🔄 Extensibility

Zhmdff.Auth is built on `TryAdd`. Register your implementations **before** `AddAuthPackage` to override defaults like `IPasswordHasher`, `IAuditLogger`, or `IPermissionResolver`.

---

## Changes

### 2026-03-10 - Security & Performance Hardening (v2.7.1)
- **Security**: Fixed an insecure hashing scheme for OTP reset generation by salting `HashOtp` calls.
- **Performance**: Added `AsNoTracking` to read instances (`GetAllAsync` and `CountAsync`) within `UserRepository` to avoid Entity Framework Core tracking overhead.

### 2026-03-08 - .NET 8 Consolidation & Migration DX (v2.7.0)
- **.NET 8 Exclusive**: Removed multi-targeting. Package targets `net8.0` exclusively for zero dependency resolution conflicts.
- **Auto-Namespace Injection**: `IDesignTimeServices` integration automatically injects `using AuthPackage.Core.Entities;` into EF Core migration files. No more manual edits required after `dotnet ef migrations add`.
- **Pinned Dependencies**: All internal NuGet dependencies use exact versions (e.g., `8.0.12`) to prevent `NU1605` downgrade warnings.
- **Frontend Redirect Fallback**: Added `AUTH_FRONTEND_URL` environment variable support for more robust Google OAuth redirects.

### 2026-03-08 - Forgot Password & OTP Reset (v2.5.0)
- Added secure multi-step password reset flow via emailed OTP.
- Integrated Mailgun as the default email provider.
- New `IMailSender` and `IPasswordResetOtpRepository` abstractions.
- Automatic session invalidation (refresh token revocation) on password reset.
- Consistent "success" responses for security (prevents user enumeration).
- Handle redirects more gracefully if `returnUrl` is absolute.
- Fix Swagger 404 by adding middleware in `AddAuthPackage`.

### 2026-03-07 - Multi-Framework Support & Reliability (v2.4.0)
- **Multi-targeting**: Package now supports both `net8.0` and `net9.0`. No more `TargetFramework` mismatch errors.
- **`MapAdminEndpoints` namespace fix**: Moved to `AuthPackage.Web.Extensions` — a single `using` now gives access to all endpoints.
- **`BaseAuthDbContextFactory` fix**: Replaced `Activator.CreateInstance` with direct construction; added clear XML docs about the required `Microsoft.EntityFrameworkCore.Design` package.
- **Version ranges on dependencies**: All NuGet dependency versions now use ranges (`[8.x, 10.0)`) so the resolver picks the correct build for your TFM automatically.
- **Docs**: Rewrote migrations guide with the correct step order and a dedicated troubleshooting table covering all known integration errors.

### 2026-03-04 - Audit Fixes & Hardening (v2.3.0)
- **GUID Alignment**: Standardized `UserDto.Id` as a string-serialized GUID for unified interop with NPM.
- **JWT Hardening**: Enforced mandatory 32-character minimum for `AUTH_JWT_SECRET`.
- **BCrypt Config**: Added `AUTH_BCRYPT_WORK_FACTOR` (default 11) for enterprise-grade control of password hashing cost.
- **DTO Sync**: Synchronized `RegisterRequest` and `User` fields across NuGet and NPM.

### 2026-03-04 - Security Hardening (v2.2.0)
- **Input Validation**: Added `InputValidator` utility and DataAnnotations to `RegisterRequest` and `LoginRequest`.
- **Security Headers**: Automatic injection of `X-Frame-Options`, `CSP`, `X-Content-Type-Options`, and `Referrer-Policy`.
- **ENV Binding**: Configuration for `Lockout` and `RateLimit` now fully supports environment variables.
- **Open Redirect Fix**: Sanitized `returnUrl` in Google Social Login callback.
- **Social Login Hardening**: Replaced static sentinel with cryptographically random `PasswordHash` for social accounts.

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).

