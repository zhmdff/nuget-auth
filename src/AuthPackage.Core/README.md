# AuthPackage.Core

The foundational library for the **AuthPackage** ecosystem. This project contains the essential entities, interfaces, and configuration models required to implement a robust, production-ready authentication system in ASP.NET Core.

## 📦 Features

- **Base Entities**: Standardized `BaseAuthUser`, `RefreshToken`, and `AuditLog` models.
- **Generic Architecture**: Interfaces for Services, Repositories, and Strategy-based components.
- **Fluent Configuration**: Strongly-typed options for JWT, Refresh Tokens, Lockout policies, and Audit logging.
- **Extensibility Points**: Defined strategy interfaces (`IPasswordHasher`, `ITokenGenerator`, etc.) to allow complete customization.

## 🚀 Getting Started

This package is the foundation of the authentication system. While it can be installed separately, it is best used as part of the **zhmdff.Auth** bundle.

### Installation

```bash
dotnet add package zhmdff.Auth
```

## 🏗️ Core Components

### 1. The User Entity

Inherit from `BaseAuthUser` to add your custom application properties while keeping authentication logic intact.

```csharp
public class ApplicationUser : BaseAuthUser
{
    public string bio { get; set; }
    public string AvatarUrl { get; set; }
}
```

### 2. Strategy Interfaces

Define how your auth system behaves by implementing or overriding these:

- `ITokenGenerator`: JWT and Refresh Token logic.
- `IPasswordHasher`: Password security (SHA256/BCrypt/Argon2).
- `ILockoutPolicy`: Brute-force protection rules.
- `IAuditLogger`: Custom activity tracking.

## 📄 License

This project is licensed under the MIT License.
