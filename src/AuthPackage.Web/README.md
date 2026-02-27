# Zhmdff.Auth.Web — The Integration Layer

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-8.0-blue)](https://dotnet.microsoft.com/)

`AuthPackage.Web` is the entry point for most developers. It orchestrates all sub-projects and exposes the high-level API needed to wire authentication into an ASP.NET Core application with minimal code.

---

## 🏛 Responsibilities

*   **Dependency Injection**: Fluent builders for registering the entire auth stack.
*   **Minimal API**: Exposing standard `/auth` endpoints (Login, Register, Logout).
*   **Authentication/Authorization Middleware**: Wires up JWT bearer validation and RBAC policies.
*   **Rate Limiting**: Integrated brute-force protection for public endpoints.
*   **Secure Cookies**: Automatic handling of `HttpOnly` refresh tokens.

---

## 🚀 One-Line Setup

The primary goal of the Web project is to achieve the "One Package, Zero Boilerplate" promise.

```mermaid
graph TD
    App[Host Application] -->|AddAuthPackage| DI[DI Container]
    DI -->|Configures| Auth[AuthService]
    DI -->|Registers| Endpoints[/auth/*]
    DI -->|Wires| Middleware[Auth Middleware]
```

---

## 📦 Features

### 1. Fluent Builder
`AddAuthPackage<TUser>` automatically reads from `IConfiguration` while allowing code-based overrides. It detects your database provider and registers the correct EF Core drivers.

### 2. Auto-Mapped Endpoints
`MapAuthEndpoints` mounts registrars, logins, and logout logic directly into your app without requiring manual controller creation.

### 3. Smart Rate Limiter
Bundles a default rate-limiting policy (`AuthPolicy`) that applies fixed-window protection to sensitive routes like `/login` and `/register`.

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
