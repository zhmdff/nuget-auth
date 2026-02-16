# AuthPackage.Infrastructure

The implementation layer of the **AuthPackage** ecosystem. This library provides concrete implementations for the interfaces defined in `AuthPackage.Core`, utilizing **Entity Framework Core** for data persistence and **BCrypt** for password security.

## 📦 Features

- **Generic DbContext**: `AuthDbContext<TUser>` with pre-configured schema for users, tokens, and audit logs.
- **Production-Ready AuthService**: Centralized logic for login, registration, and token rotation with built-in **DB Transactions**.
- **Secure Token Hashing**: Uses **SHA256** deterministic hashing for refresh tokens to ensure both security and database performance.
- **Default Repositories**: Ready-to-use implementations for `IUserRepository`, `IRefreshTokenRepository`, and `IAuditLogRepository`.
- **Strategy Implementations**:
  - `BCryptPasswordHasher`: High-security password hashing.
  - `TokenGenerator`: JWT creation and SHA256 refresh token management.
  - `TokenCleanupService`: Background service to purge expired tokens.

## 🚀 Getting Started

This package is included automatically when you install the **zhmdff.Auth** bundle.

### Installation

```bash
dotnet add package zhmdff.Auth
```

## 🏗️ Key Components

### 1. AuthDbContext<TUser>

A generic base class for your database context. It automatically handles the mapping for `RefreshToken` and `AuditLog` entities.

### 2. Transactional Service Layer

The `AuthService` handles complex operations (like registration or login) by wrapping multiple repository calls into a single database transaction, ensuring data integrity.

### 3. Background Cleanup

Includes a `TokenCleanupService` (BackgroundService) that automatically cleans up expired refresh tokens from your database on a configurable interval.

## 📄 License

This project is licensed under the MIT License.
