# Zhmdff.Auth.Core — The Foundation Layer

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.Core-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/)

`AuthPackage.Core` is the zero-dependency foundation of the Zhmdff.Auth ecosystem. It defines the essential contracts, entities, and configuration models that drive the entire authentication stack.

---

## 🏛 Core Responsibility

This layer follows the **Dependency Inversion Principle**. It contains no implementation details (no database logic, no hashing algorithms, no web framework dependencies). It defines *what* the system should do, while other layers define *how*.

```mermaid
graph LR
    Core[AuthPackage.Core] -->|Interfaces/Entities| Infrastructure[AuthPackage.Infrastructure]
    Core -->|Interfaces/Entities| Web[AuthPackage.Web]
    Core -->|Interfaces/Entities| Admin[AuthPackage.AdminAPI]
```

---

## 📦 Key Components

### 1. Domain Entities
*   **BaseAuthUser**: The polymorphic base for your user system. Includes security metadata (failed attempts, lockout, soft-delete).
*   **Role & Permission**: Dynamic RBAC system allowing granular control at runtime.
*   **AuditLog**: Immutable schema for tracking security events.
*   **RefreshToken**: Secure schema for session persistence.

### 2. Strategy Interfaces
The "Brain" of the system is replaceable via these contracts:
*   `IPasswordHasher`: Secure hashing (e.g., BCrypt, Argon2).
*   `ITokenGenerator`: JWT and Refresh Token emission.
*   `ILockoutPolicy`: Rules for account protection.
*   `IPermissionResolver`: Logic for resolving complex RBAC chains.

### 3. Options Models
Strongly-typed configurations for:
*   JWT Lifespan & Signing.
*   Refresh Token Rotation.
*   Account Lockout Thresholds.
*   Security Cookie Policies.

---

## 🚀 Architectural Benefits

*   **Purity**: No external DLL bloat. Works in any C# environment (Mobile, Web, Cloud).
*   **Replaceability**: Every major component is an interface. Swap BCrypt for Argon2 in seconds without touching core logic.
*   **Type Safety**: Centralized `AuthResult` and `AuthOptions` objects ensure consistency across the entire pipeline.

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
