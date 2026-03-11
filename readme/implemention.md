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

## 3. Database & Migrations Setup
Zhmdff.Auth handles the `DbContext` internally, but due to limitations in the EF Core CLI with generic types, you must create a concrete `DbContext` in your own application.

### Create a Concrete Context
In your project, create a new class that inherits from `AuthDbContext<TUser>`, where `TUser` is your custom user class.

```csharp
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

namespace YourProject.Data;

// Important: If your user class is also named ApplicationUser, you may need to use an alias
// to avoid conflicts with the library's internal types.
using MyUser = YourProject.Models.ApplicationUser;

public class AppDbContext : AuthDbContext<MyUser>
{
    public AppDbContext(DbContextOptions<AuthDbContext<MyUser>> options) : base(options) { }
}
```

Remember to explicitly register this context *before* calling `AddAuthPackage`:
```csharp
builder.Services.AddDbContext<AuthDbContext<MyUser>, AppDbContext>(opt => {
    // Make sure to use the correct provider (UseNpgsql or UseSqlServer)
    opt.UseSqlServer(builder.Configuration["AUTH_DB_CONNECTION_STRING"],
        x => x.MigrationsAssembly("YourProjectAssemblyName"));
});
```

### Initial Migration
Since the package is external, you must generate the initial database schema in your own project.

```bash
dotnet ef migrations add InitialAuthSchema --context AppDbContext --output-dir Data/Migrations
dotnet ef database update --context AppDbContext
```

---

## 4. CORS Strategy
The package includes **built-in CORS support**. You do not need to configure CORS manually in your `Program.cs` unless you have very specific requirements outside of Authentication.

*   **Default Behavior**: If `AUTH_FRONTEND_URL` is set, it is automatically added to the allowed origins.
*   **Multiple Origins**: Use `AUTH_CORS_ALLOWED_ORIGINS` (a comma-separated string).
*   **Usage**: The CORS middleware is automatically injected when you call `app.UseAuthPackage<TUser>()`.

---

## 5. Middleware Pipeline
Order is critical in ASP.NET Core. Ensure your `Program.cs` follows this sequence:

```csharp
var app = builder.Build();

// 1. Auth & CORS (Injected by the package)
app.UseAuthPackage<ApplicationUser>();

// 2. Standard ASP.NET Core authentication and authorization middlewares
app.UseAuthentication();
app.UseAuthorization();

// 3. Map your endpoints
app.MapAuthEndpoints<ApplicationUser>();
app.MapAdminEndpoints();
```

---

## 6. Required Configuration Checklist
Ensure these environment variables are set in your `.env` file or `appsettings.json` before starting the application:

- [ ] `AUTH_JWT_SECRET`: A long, random string (minimum 32 characters).
- [ ] `AUTH_DB_CONNECTION_STRING`: A valid connection string to your database.
- [ ] `AUTH_DB_PROVIDER`: `postgres` or `mssql`.
- [ ] `AUTH_ENV_SECRET`: An integrity key for your environment.
- [ ] `AUTH_FRONTEND_URL`: The base URL of your frontend application.

---

## 7. Troubleshooting Common Issues
*   **"Table not found" errors**: Ensure you have run `dotnet ef database update`.
*   **CORS errors**: Check that `AUTH_CORS_ALLOWED_ORIGINS` includes the correct origin for your frontend application (e.g., `http://localhost:3000`).
*   **Namespace errors**: Always ensure `using Zhmdff.Auth;` is present at the top of your `Program.cs`.
