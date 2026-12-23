# Zhmdff.Auth.Infrastructure.Design

**Version:** `5.0.0` | **Target Frameworks:** `net8.0;net10.0` | **License:** MIT

Design-time `dotnet ef` tooling factory (`BaseAuthDbContextFactory`) for **Zhmdff.Auth**.

This package was split out of `Zhmdff.Auth.Infrastructure` so non-web and mobile/AOT targets carry zero `Microsoft.EntityFrameworkCore.Design` assembly surface.

## Installation

Reference this package **only** from the backend project where you run `dotnet ef migrations`:

```bash
dotnet add package Zhmdff.Auth.Infrastructure.Design
```

Never reference it from a mobile/AOT target.

## Related Packages

- **`Zhmdff.Auth.Infrastructure`** — Runtime EF Core data layer and services.
- **`Zhmdff.Auth`** — Full ASP.NET Core integration.

For full documentation, see the [GitHub repository](https://github.com/zhmdff/AuthPackage).
