# Zhmdff.Auth — Enterprise Authentication for ASP.NET Core 8+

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
using AuthPackage.Web.Extensions;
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

## 📝 License
MIT License. Created and maintained by [Mahmud Ahmadov](https://github.com/zhmdff).

