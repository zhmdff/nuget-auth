# Zhmdff.Auth.Infrastructure — The Engine Room

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.Infrastructure-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-green)](https://learn.microsoft.com/en-us/ef/core/)

`Zhmdff.Auth.Infrastructure` provides the heavy-duty implementation of the protocols defined in `Core`. It handles data persistence, cryptographic operations, and complex business workflows.

---

## 🏗 Key Responsibilities

*   **Persistence**: Repository implementations for all entities with **PostgreSQL** and **MSSQL** support.
*   **Security Logic**: BCrypt-based password hashing and SHA256-hashed refresh tokens.
*   **Service Layer**: Centralized business logic in `AuthService` and `AdminService`.
*   **Background Maintenance**: Automated cleanup of expired sessions via `TokenCleanupService`.
*   **Seeding**: Automatic SuperAdmin creation on startup if configured.

---

## 🛠 Feature Set

### 1. Multi-Provider DbContext
`AuthDbContext<TUser>` is pre-configured with optimized indexes for high-concurrency identity lookups. It handles provider-specific syntax (Postgres/MSSQL) automatically.

### 2. Consolidated Services
Logic for registration, login, token rotation, and administrative tasks is centralized in the Infrastructure layer, keeping the Web layer thin and focused on route mapping.

### 3. Secure Token Family Logic
Implements rotation-reuse detection to prevent session hijacking via refresh token reuse.

---

## 🚀 Architectural Stack

*   **ORM**: Entity Framework Core 8.
*   **Hashing**: BCrypt.Net-Next.
*   **Mailing**: Integrated Mailgun and Brevo support.
*   **Database Providers**: Npgsql & Microsoft.Data.SqlClient.

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
