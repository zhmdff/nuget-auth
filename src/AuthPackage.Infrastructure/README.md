# Zhmdff.Auth.Infrastructure — The Engine Room

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.Infrastructure-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-green)](https://learn.microsoft.com/en-us/ef/core/)

`AuthPackage.Infrastructure` provides the heavy-duty implementation of the protocols defined in `Core`. It handles data persistence, cryptographic operations, and complex business workflows using **Entity Framework Core** and **System.Security**.

---

## 🏗 Key Responsibilities

*   **Persistence**: Generic repositories for all entities with **PostgreSQL** and **MSSQL** support.
*   **Security Logic**: BCrypt-based password hashing and SHA256-hashed refresh tokens.
*   **Workflow Orchestration**: Transactional logic for registration, login, and token rotation.
*   **Background Maintenance**: Automated cleanup of expired sessions and records.

---

## 🛠 Feature Set

### 1. Multi-Provider DbContext
`AuthDbContext<TUser>` is pre-configured with optimized indexes for high-concurrency identity lookups. It handles provider-specific syntax automatically.

### 2. Transactional Auth Services
The `AuthService` ensures that operations like registration create the user, assign roles, and write audit logs in a single atomic transaction.

### 3. Secure Token Family Logic
Implements rotation-reuse detection. If an attacker uses a stolen, revoked refresh token, the infrastructure identifies the breach and revokes the **entire family** of tokens.

---

## 🚀 Architectural Stack

*   **ORM**: Entity Framework Core 8.
*   **Hashing**: BCrypt.Net-Next (Adaptive cost).
*   **Tokens**: System.IdentityModel.Tokens.Jwt.
*   **Database Providers**: Npgsql (Postgres) & Microsoft.Data.SqlClient (MSSQL).

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
