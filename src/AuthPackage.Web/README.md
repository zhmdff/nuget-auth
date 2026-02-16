# zhmdff.Auth

The primary package for the **zhmdff Authentication** ecosystem. This library bundles Core, Infrastructure, and Web layers into a single, easy-to-use package for ASP.NET Core applications.

## 📦 Features

- **All-in-One Bundle**: Install one package, get the full auth stack.
- **Fluent DI Registration**: One-line setup via `AddAuthPackage<TUser>`.
- **Advanced Minimal API**: Automatically expose `/auth` endpoints without writing controllers.
- **JWT & Policy Integration**: Automatic configuration of `AdminOnly`, `SuperAdminOnly`, and `AtLeastLevel2` authorization policies.
- **Secure Cookie Support**: Built-in support for `HttpOnly`, `Secure`, and `SameSite` refresh token cookies.

## 🚀 Getting Started

### Installation

```bash
dotnet add package zhmdff.Auth
```

## 🏗️ Core Components

### 1. AddAuthPackage Extension

Registers all required services from Core and Infrastructure with sensible production-ready defaults.

### 2. MapAuthEndpoints

A powerful extension that injects standard authentication endpoints directly into your application's routing table.

### 3. Predefined Policies

Standardizes your authorization logic across the application using built-in roles and admin levels.

## 📄 License

This project is licensed under the MIT License.
