# Zhmdff.Auth v2.0.0 — Enterprise Authentication for ASP.NET Core 8+

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![Version](https://img.shields.io/badge/version-2.0.0-orange)](https://github.com/zhmdff/AuthPackage)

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
*   **Database Agnostic**: Switch between **PostgreSQL** and **SQL Server** via environment variables.
*   **SuperAdmin Seeder**: Bootstrap your system using environment variables on first run.
*   **Emergency Access**: "Break-glass" system for 5-minute SuperAdmin access via secure headers.
*   **Audit Trail**: Immutable logs of every action, registration to permission changes.
*   **Security Built-in**: Account lockout, soft-delete, BCrypt hashing, and rate-limiting.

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

*   `POST /register`: Payload: `{ identifier, password, fullName }`.
*   `POST /login`: Primary login. Supports multi-identifier lookup.
*   `POST /refresh`: Uses cookie or body `{ refreshToken }`.
*   `POST /logout`: Revokes entire refresh token family.
*   `POST /change-password`: Updates password (Auth Required).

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

builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration);
```

---

## 🛡 Security Hardening

*   **Token Families**: If a refresh token is stolen and reused, the entire "family" is revoked immediately.
*   **Account Lockout**: 5 failed attempts = 15 minute lockout (Configurable).
*   **Soft Delete**: Users are marked `IsDeleted`, preserving relations and audit integrity.
*   **Hashing**: BCrypt.Net-Next (industry standard).

---

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).
