# Zhmdff.Auth — Enterprise Authentication for ASP.NET Core 8

Zhmdff.Auth is a production-ready, modular authentication library that eliminates at least 40 hours of repetitive identity infrastructure coding. It provides a complete identity system with Dynamic RBAC, Audit Logging, and Enterprise-grade security out of the box.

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

## 📚 Documentation

Detailed guides for every aspect of the package:

*   🛠️ **[Implementation Readiness](readme/implemention.md)**: Hardware/Software requirements and database factory setup.
*   📖 **[Complete Usage Guide](readme/usage.md)**: Manual setup, custom user types, and social login.
*   🔐 **[API Reference](readme/endpoints.md)**: Full list of `/auth` and `/admin` endpoints.
*   🎨 **[Frontend Integration](readme/frontend-rules.md)**: Token management and flow patterns.
*   ⚙️ **[Configuration Options](readme/options.md)**: Complete reference of all environment variables and code properties.
*   🤫 **[Secrets & Config](readme/secrets.md)**: Quick reference for critical environment secrets.

---

## 🚀 High-Level Capabilities

*   **Multi-Identifier Login**: Authenticate via **Email**, **Username**, or **Phone Number** seamlessly.
*   **Dynamic RBAC**: Create roles and permissions on-the-fly via Admin API.
*   **JWT Hardening**: Access tokens + rotating Refresh Tokens with family-level revocation.
*   **Database Agnostic**: Switch between **PostgreSQL** and **SQL Server** via environment variables.
*   **Google OAuth**: First-class social login via Google.
*   **Emergency Access**: "Break-glass" system for SuperAdmin access via secure headers.
*   **Audit Trail**: Immutable logs of every action, from registration to permission changes.
*   **Strongly-Typed Responses**: All auth responses use `UserDto` for type safety.
*   **Optional Password-Reset Flow**: Enable or disable the password reset feature via a simple configuration flag.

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
using Zhmdff.Auth;

var builder = WebApplication.CreateBuilder(args);

// Optional: Custom User Type (inherit from BaseAuthUser)
public class MyUser : BaseAuthUser { }

// 1. Register Services
builder.Services.AddAuthPackage<MyUser>(builder.Configuration);

var app = builder.Build();

// 2. Configure Middleware Pipeline
app.UseAuthPackage<MyUser>(applyMigrationsOnStartup: true);
app.UseAuthentication();
app.UseAuthorization();

// 3. Map Endpoints
app.MapAuthEndpoints<MyUser>(); // /auth/*
app.MapAdminEndpoints();        // /admin/*

app.Run();
```

---

## 🔄 Extensibility

Zhmdff.Auth is built on `TryAdd`. Register your implementations **before** `AddAuthPackage` to override defaults like `IPasswordHasher`, `IAuditLogger`, or `IPermissionResolver`.

---

## 🛠 Migration Guide (v3.2.0)

### ⚠️ Breaking Changes
*   **Emergency Access**: `EmergencyAccessUserId` is now a fixed, non-zero GUID (`99999999-9999-9999-9999-999999999999`). If your code checked for `Guid.Empty` to identify emergency access, update it to use `BaseAuthUser.EmergencyAccessUserId`.
*   **Social Auth URLs**: The Google callback URL has changed from `/auth/google-callback` to `/auth/google/callback` to support the new generalized provider system.

### 🆕 New Integration Requirements
*   **2FA Handling**: The `AuthResult` returned by `LoginAsync` and `SocialLoginAsync` now includes a `RequiresTwoFactor` flag. If `true`, the client must prompt for a TOTP code and call `/auth/mfa/verify`.

---

## Changes

### 2026-04-03 - Security & Extensibility Update (v3.2.0)
- **TOTP 2FA**: Implemented TOTP-based Two-Factor Authentication using `Otp.NET`.
- **Pluggable Social Auth**: Introduced `I0AuthProvider` interface for adding custom OAuth providers without modifying core code.
- **SMTP & Gmail Support**: Added built-in support for standard SMTP and pre-configured Gmail mailing via `MailKit`.
- **Automated Audit Logging**: Implemented `AuthServiceLoggingDecorator` to ensure all auth events are logged automatically.
- **Emergency Access Fix**: Replaced `Guid.Empty` with a dedicated `EmergencyAccessUserId` constant to prevent collision risks.
- **C# Integration Tests**: Ported integration tests to C# using `WebApplicationFactory` for better maintainability.

### 2026-03-11 - Documentation Hardening (v3.1.3)
- **Implementation DX**: Added mandatory notice for `Microsoft.EntityFrameworkCore.Design` in startup projects to prevent common migration errors.

### 2026-03-11 - Documentation and Analysis (v3.0.1)
- **Comprehensive Analysis**: Generated a detailed report on security, performance, and scalability.
- **Documentation Update**: Updated all README files to be more accurate and comprehensive.

### 2026-03-10 - Namespace Unification & Architecture Consolidation (v3.0.0)
- **Namespace Unification**: Renamed all projects and namespaces to standardized `Zhmdff.Auth`.
- **Project Consolidation**: Merged redundant projects (AdminAPI, Seeder, EmergencyAccess) into core components.
- **Service Layer**: Extracted business logic from extension methods into dedicated `AuthService` and `AdminService` within Infrastructure.
- **Improved DI**: Reduced configuration friction with a single `using Zhmdff.Auth;` for all features.
- **Configurable Access**: Added `AUTH_REGISTER_ALLOW_ANONYMOUS` to control registration policy (Anonymous by default, SuperAdmin only if disabled).

### 2026-03-10 - Configurable Features & Brevo Support (v2.8.0)
- **Features**: Made the forgot password and reset password flow entirely optional (`AUTH_PASSWORD_RESET_ENABLED`).
- **Features**: Added **Brevo** as a supported email provider for OTPs.
- **Modularity**: Heavy features (Mail, OTP) are now only injected if enabled, keeping the package lightweight.

### 2026-03-10 - Security & Performance Hardening (v2.7.1)
- **Security**: Fixed an insecure hashing scheme for OTP reset generation.
- **Performance**: Added `AsNoTracking` to read instances within `UserRepository` to omit EF Core tracking overhead.

### 2026-03-08 - .NET 8 Consolidation & Migration DX (v2.7.0)
- **.NET 8 Exclusive**: Removed multi-targeting. Package targets `net8.0` exclusively.
- **Auto-Namespace Injection**: `IDesignTimeServices` integration automatically injects usings into EF Core migration files.
- **Frontend Redirect Fallback**: Added `AUTH_FRONTEND_URL` environment variable support for Google OAuth redirects.

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).

