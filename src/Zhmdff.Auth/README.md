# Zhmdff.Auth — The Integration Layer

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-8.0-blue)](https://dotnet.microsoft.com/)

`Zhmdff.Auth` (the Web layer) is the entry point for most developers. It orchestrates all sub-projects and exposes the high-level API needed to wire authentication into an ASP.NET Core application with minimal code.

---

## 🏛 Responsibilities

*   **Dependency Injection**: Fluent builders for registering the entire auth stack via `AddAuthPackage`.
*   **Minimal API**: Exposing standard `/auth` (Login, Register, Logout) and `/admin` endpoints.
*   **Pipeline Configuration**: Middleware for JWT validation, RBAC, and security headers via `UseAuthPackage`.
*   **Rate Limiting**: Integrated brute-force protection for public endpoints.
*   **Secure Cookies**: Automatic handling of `HttpOnly` refresh tokens.

---

## 🚀 One-Line Setup

The primary goal of the Web project is to achieve the "One Package, Zero Boilerplate" promise.

```mermaid
graph TD
    App[Host Application] -->|AddAuthPackage| DI[DI Container]
    DI -->|Configures| Auth[AuthService]
    DI -->|Registers| Endpoints[/auth/* & /admin/*]
    DI -->|Wires| Middleware[Auth Middleware]
```

### User Integration
```csharp
builder.Services.AddAuthPackage<ZhmdffAuthUser>(builder.Configuration);
// ...
app.UseAuthPackage<ZhmdffAuthUser>();
app.MapAuthEndpoints<ZhmdffAuthUser>();
app.MapAdminEndpoints<ZhmdffAuthUser>();
```

---

## 📦 Features

### 1. Fluent Builder
`AddAuthPackage<TUser>` automatically reads from `IConfiguration` while allowing code-based overrides. It detects your database provider and registers the correct EF Core drivers.

### 2. Auto-Mapped Endpoints
`MapAuthEndpoints` and `MapAdminEndpoints` mount all necessary logic directly into your app without requiring manual controller creation.

### 3. TOTP 2FA Integration
`Zhmdff.Auth` now exposes `/auth/mfa/setup` and `/auth/mfa/verify` endpoints for seamless Two-Factor Authentication.

### 4. Pluggable Social Auth
The new `I0AuthProvider` system allows developers to register custom social authentication providers that are automatically picked up by the endpoint mapper.

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
