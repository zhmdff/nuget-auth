# Zhmdff.Auth.Infrastructure

**Version:** `5.0.0` | **Target Frameworks:** `net6.0;net8.0;net10.0` | **License:** MIT

EF Core data layer, repositories, services, mail senders, OAuth providers, and default security strategies for **Zhmdff.Auth**.

**Zero ASP.NET Core and zero `Microsoft.EntityFrameworkCore.Design` dependency** — safe for non-web consumers including mobile/AOT (MAUI, Android, iOS), desktop, and console apps.

## Installation

```bash
dotnet add package Zhmdff.Auth.Infrastructure
```

## Quick Start (Non-Web Consumers)

```csharp
using Microsoft.Extensions.DependencyInjection;
using Zhmdff.Auth;

var options = new AuthPackageOptions();
AuthPackageOptions.BindFromEnvironment(options, configuration);

services.AddAuthPackageCore<MyUser, MyDbContext>(options);
```

`AddAuthPackageCore` registers:
- `AuthDbContext<TUser>` (supports `mssql`, `postgres`, and `sqlite`)
- `UnitOfWork<TUser, TContext>` and all auth repositories
- Core services (`AccountService`, `TokenService`, `MfaService`, `ResetService`, `AuthService`, `AdminService`) wrapped with audit logging decorators
- Default strategies (`BCryptPasswordHasher`, `TokenGenerator`, `DefaultLockoutPolicy`, `DefaultRegistrationPolicy`, `DefaultPermissionResolver`, `DefaultClaimsTransformer`, `DefaultUserClaimsEnricher`, `DefaultAuditLogger`, `DefaultAuthEventHandler`)
- Mail senders (`smtp`, `gmail`, `brevo`, `mailgun`) when `PasswordReset.Enabled` is `true`
- OAuth providers (`Google`, `GitHub`, `Facebook`, `Apple`) when `OAuth.Enabled` and provider flags are `true`
- Hosted services (`TokenCleanupService`, `AuditFlushService`, `SuperAdminSeeder`)

## EF Core Design-Time Tooling

Design-time `dotnet ef` support (`BaseAuthDbContextFactory`) lives in the separate **`Zhmdff.Auth.Infrastructure.Design`** package so mobile/AOT targets never pull in `Microsoft.EntityFrameworkCore.Design`.

## Related Packages

- **`Zhmdff.Auth.Core`** — Domain models, DTOs, interfaces, and options (referenced automatically).
- **`Zhmdff.Auth`** — Full ASP.NET Core integration (Minimal API endpoints, middleware, JWT/CORS/rate-limit setup).
- **`Zhmdff.Auth.Infrastructure.Design`** — Design-time `dotnet ef` tooling (`net8.0` and `net10.0`).

For complete configuration reference and endpoint documentation, see the [`Zhmdff.Auth` README](https://www.nuget.org/packages/Zhmdff.Auth) or the [GitHub repository](https://github.com/zhmdff/AuthPackage).
