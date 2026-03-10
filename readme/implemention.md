# Zhmdff.Auth Implementation Readiness Guide

Before adding **Zhmdff.Auth** to your project, follow this checklist to ensure your architecture is ready for integration.

---

## 1. Prerequisites
*   **Framework**: .NET 8.0 or higher.
*   **Database**: An instance of **PostgreSQL** or **SQL Server**.
*   **EF Core Tools**: Install the global tool for migrations:
    ```bash
    dotnet tool install --global dotnet-ef
    ```

---

## 2. Define Your User Entity
The package is generic and requires a user type that inherits from `BaseAuthUser`. This allows you to add custom fields (like Profile Picture, Bio, or Department) while keeping the core identity logic isolated.

```csharp
using Zhmdff.Auth;

public class ApplicationUser : BaseAuthUser
{
    // Add your custom properties here
    public string? AvatarUrl { get; set; }
}
```

---

## 3. Database & Migrations setup
Zhmdff.Auth handles the `DbContext` internally, but because EF CLI has bugs when discovering generic classes, you must create a concrete DbContext in your codebase.

### Create a Concrete Context
In your project root, create a class that inherits from `AuthDbContext<TUser>`.

```csharp
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

namespace YourProject.Data;

// Important: Alias your ApplicationUser if it conflicts with the library!
using MyUser = YourProject.Models.ApplicationUser;

public class AppDbContext : AuthDbContext<MyUser>
{
    public AppDbContext(DbContextOptions<AuthDbContext<MyUser>> options) : base(options) { }
}
```

Remember to explicitly register this context *before* `AddAuthPackage`:
```csharp
builder.Services.AddDbContext<AuthDbContext<MyUser>, AppDbContext>(opt => {
    opt.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"], 
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

### Initial Migration
Since the package is external, you must generate the initial tables in your own project passing the explicitly named context:
```bash
dotnet ef migrations add InitialAuth --context AppDbContext --output-dir Data/Migrations
dotnet ef database update --context AppDbContext
```

---

## 4. CORS Strategy
The package includes **built-in CORS support**. You do not need to configure CORS manually in your `Program.cs` unless you have very specific requirements outside of Authentication.

*   **Default Behavior**: If `AUTH_FRONTEND_URL` is set, it is automatically added to the allowed origins.
*   **Multiple Origins**: Use `AUTH_CORS_ALLOWED_ORIGINS` (comma-separated).
*   **Usage**: The middleware is automatically injected when you call `app.UseAuthPackage<TUser>()`.

---

## 5. Middleware Pipeline
Order is critical in ASP.NET Core. Ensure your `Program.cs` follows this sequence:

```csharp
var app = builder.Build();

// 1. Auth & CORS (Injected by package)
app.UseAuthPackage<ApplicationUser>();

// 2. Standard ASP.NET middlewares
app.UseAuthentication();
app.UseAuthorization();

// 3. Map your endpoints
app.MapAuthEndpoints<ApplicationUser>();
app.MapAdminEndpoints();
```

---

## 6. Required Configuration Checklist
Ensure these are set in your `.env` or `appsettings.json` before starting the app:

- [ ] `AUTH_JWT_SECRET`: Minimum 32 characters.
- [ ] `AUTH_DB_CONNECTION_STRING`: Valid connection string.
- [ ] `AUTH_DB_PROVIDER`: `postgres` or `mssql`.
- [ ] `AUTH_ENV_SECRET`: Integrity key for your environment.
- [ ] `AUTH_FRONTEND_URL`: Used for CORS and OAuth redirects.

---

## 7. Troubleshooting Common Issues
*   **Missing Table Errors**: Ensure you ran `dotnet ef database update`.
*   **CORS Blocked**: Check `AUTH_CORS_ALLOWED_ORIGINS` includes your frontend port (e.g., `http://localhost:3000`).
*   **Namespace Errors**: Always ensure `using Zhmdff.Auth;` is present.
