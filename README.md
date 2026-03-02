# Zhmdff.Auth v2.0.9 — Enterprise Authentication for ASP.NET Core 8+

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![Version](https://img.shields.io/badge/version-2.0.9-orange)](https://github.com/zhmdff/AuthPackage)
[![CI](https://github.com/zhmdff/AuthPackage/actions/workflows/ci.yml/badge.svg)](https://github.com/zhmdff/AuthPackage/actions/workflows/ci.yml)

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
    Seeder[AuthPackage.Seeder] -->|Bootstrap| Infrastructure
    Emergency[EmergencyAccess] -->|Header Bypass| Web
```

---

## 🚀 High-Level Capabilities

*   **Multi-Identifier Login**: Authenticate via **Email**, **Username**, or **Phone Number** seamlessly.
*   **Dynamic RBAC**: Create roles and permissions on-the-fly via Admin API.
*   **JWT Hardening**: Access tokens + rotating Refresh Tokens with family-level revocation.
*   **Database Agnostic**: Switch between **PostgreSQL** and **SQL Server** via environment variables. Provider-aware filtered indexes ensure compatibility with both databases.
*   **Google OAuth**: First-class social login via Google — auto create/link user accounts.
*   **SuperAdmin Seeder**: Bootstrap your system using environment variables on first run.
*   **Emergency Access**: "Break-glass" system for 5-minute SuperAdmin access via secure headers.
*   **Audit Trail**: Immutable logs of every action, registration to permission changes.
*   **Security Built-in**: Account lockout, soft-delete, BCrypt hashing, password strength validation, and rate-limiting.
*   **Strongly-Typed Responses**: All auth responses use `UserDto` for type safety — no anonymous objects or `object` casting needed.

---

## 📦 Installation

```bash
dotnet add package Zhmdff.Auth --version 2.0.0
```

> [!TIP]
> **Zero Extra Dependencies**: This package automatically bundles the required EF Core drivers for both **PostgreSQL** (`Npgsql`) and **SQL Server** (`Microsoft.Data.SqlClient`). You do **not** need to install additional database provider packages.

---

## ⚙️ Mandatory Configuration

The package utilizes a **fail-fast** startup validator. Ensure these are set in your Environment.

| Variable | Requirement | Description |
| :--- | :--- | :--- |
| `AUTH_JWT_SECRET` | Mandatory | Signing key (min 32 chars). |
| `AUTH_JWT_ISSUER` | Mandatory | Valid issuer string. |
| `AUTH_JWT_AUDIENCE` | Mandatory | Valid audience string. |
| `AUTH_DB_PROVIDER` | Mandatory | `postgres` or `mssql`. |
| `AUTH_DB_CONNECTION_STRING`| Mandatory | Full EF Core connection string. |
| `AUTH_ENV_SECRET` | Mandatory | Secret to verify environment integrity. |

### Optional Configuration

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AUTH_JWT_EXP_MINUTES` | `60` | Access token expiry in minutes. |
| `AUTH_REFRESH_TOKEN_EXP_DAYS` | `7` | Refresh token expiry in days. |
| `AUTH_PROJECT_ID` | — | Unique project identifier for multi-project JWT isolation. |
| `AUTH_PASSWORD_MIN_LENGTH` | `8` | Minimum password length. |
| `AUTH_PASSWORD_REQUIRE_UPPERCASE` | `true` | Require at least one uppercase letter. |
| `AUTH_PASSWORD_REQUIRE_LOWERCASE` | `true` | Require at least one lowercase letter. |
| `AUTH_PASSWORD_REQUIRE_DIGIT` | `true` | Require at least one digit. |
| `AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR` | `false` | Require at least one special character. |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | `false` | Enable break-glass access system. |
| `AUTH_EMERGENCY_ACCESS_KEY` | — | Secret key for emergency access (required if enabled). |
| `AUTH_GOOGLE_ENABLED` | `false` | Enable Google OAuth social login. |
| `AUTH_GOOGLE_CLIENT_ID` | — | Google OAuth 2.0 Client ID. |
| `AUTH_GOOGLE_CLIENT_SECRET` | — | Google OAuth 2.0 Client Secret. |

---

## ⚡ Quick Start

```csharp
using AuthPackage.Web.Extensions;
using AuthPackage.Core.Entities;

var builder = WebApplication.CreateBuilder(args);

// 1. Register Services (Loads from IConfiguration + Environment)
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);

var app = builder.Build();

// 2. Configure Middleware Pipeline
app.UseAuthPackage<ApplicationUser>(applyMigrationsOnStartup: true);
app.UseEmergencyAccess<ApplicationUser>(); // Optional: Break-glass access
app.UseAuthentication();
app.UseAuthorization();

// 3. Map Endpoints
app.MapAuthEndpoints<ApplicationUser>(); // /auth/*
app.MapAdminEndpoints();                 // /admin/*

app.Run();
```

---

## 📚 Endpoints Reference

### 🔐 Auth Endpoints (`/auth`)
*Anonymous access, rate-limited.*

*   `POST /register`: Payload: `{ identifier, password, fullName }`. Validates password strength.
*   `POST /login`: Primary login. Supports multi-identifier lookup.
*   `POST /refresh`: Uses cookie or body `{ refreshToken }`.
*   `POST /logout`: Revokes entire refresh token family.
*   `POST /change-password`: Updates password (Auth Required). Validates new password strength.
*   `GET /auth/google`: Initiates Google OAuth redirect flow. Accepts optional `?returnUrl=`.
*   `GET /auth/google-callback`: Handles Google callback, creates/links user, sets refresh cookie.

> [!NOTE]
> Google endpoints must be registered explicitly in your `Program.cs`. See USAGE.md section 10 for the full setup.

### 🛡 Admin Endpoints (`/admin`)
*Requires Authentication + Specific Permissions. SuperAdmin bypasses all.*

| Resource | Action | Permission Required |
| :--- | :--- | :--- |
| Users | List | `Users.Read` |
| Users | Update Status | `Users.Write` |
| Users | Soft-Delete | `Users.Write` |
| Roles | Assign to User | `Roles.Assign` |
| Roles | Create | `Roles.Create` |
| Audit | Query | `Audit.View` |

---

## 🔒 Password Strength Validation

Passwords are validated on registration and password change using configurable rules:

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration, opt =>
{
    opt.Password.MinLength = 10;
    opt.Password.RequireUppercase = true;
    opt.Password.RequireLowercase = true;
    opt.Password.RequireDigit = true;
    opt.Password.RequireSpecialChar = true;
});
```

Or via environment variables (see Optional Configuration above).

---

## 🆘 Emergency Access (Break-Glass)

Critical for recovery. If `AUTH_EMERGENCY_ACCESS_ENABLED` is true:
1.  Add Header: `X-Auth-Emergency: {AUTH_EMERGENCY_ACCESS_KEY}`
2.  Any request will return a **5-minute SuperAdmin JWT**.
3.  All usage is audited under the `EmergencyAccessUsed` action.

---

## 🔄 Extensibility (Custom Strategies)

Zhmdff.Auth is built on `TryAdd`. Register your implementations **before** `AddAuthPackage`.

```csharp
// Override Audit Logging
builder.Services.AddScoped<IAuditLogger, CustomCloudWatchLogger>();
// Add Custom JWT Claims
builder.Services.AddScoped<IUserClaimsEnricher, MyProjectClaimsEnricher>();
// Use Argon2 instead of BCrypt
builder.Services.AddScoped<IPasswordHasher, Argon2PasswordHasher>();

builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

### Replaceable Interfaces

| Interface | Default | Purpose |
| :--- | :--- | :--- |
| `IPasswordHasher` | BCrypt | Password hashing algorithm |
| `IAuditLogger` | DB-backed | Audit event persistence |
| `IAuthEventHandler` | Console logging | Event hooks (login, lockout, etc.) |
| `ILockoutPolicy` | 5 attempts / 15 min | Account lockout behavior |
| `IPermissionResolver` | Role-based DB lookup | Permission evaluation |
| `IUserClaimsEnricher` | No-op | Custom JWT claims |
| `ITokenGenerator` | JWT + SHA256 refresh | Token generation |

---

## 🛡 Security Hardening

*   **Token Families**: If a refresh token is stolen and reused, the entire "family" is revoked immediately.
*   **Account Lockout**: 5 failed attempts = 15 minute lockout (Configurable).
*   **Soft Delete**: Users are marked `IsDeleted`, preserving relations and audit integrity.
*   **Hashing**: BCrypt.Net-Next (industry standard, replaceable).
*   **Password Strength**: Configurable minimum length, uppercase, lowercase, digit, and special character requirements.
*   **Consistent Unit of Work**: All database operations and audit logs are persisted atomically within transactions.

---

## 🧩 Strongly-Typed Responses

All auth responses return a `UserDto` with typed properties:

```csharp
public class UserDto
{
    public Guid Id { get; set; }
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FullName { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool EmailConfirmed { get; set; }
    public bool PhoneNumberConfirmed { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public List<string>? Roles { get; set; }
}
```

No more anonymous objects or `object` casting required.

---

## 🧪 Testing

The package includes a test suite covering critical components:

```bash
dotnet test
```

Test coverage includes:
- Password validation (strength rules, edge cases)
- Lockout policy (attempt counting, threshold locking, reset)
- Password hashing (BCrypt generation, verification, salt uniqueness)
- Identifier detection (phone number, email, username parsing)

---

## 🔄 CI/CD

GitHub Actions workflow is included (`.github/workflows/ci.yml`):
- Builds on every push/PR to `main` and `develop`
- Runs all tests automatically
- Packs NuGet package on `main` branch pushes

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
