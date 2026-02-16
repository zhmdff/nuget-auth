# Usage Guide: AuthPackage

This guide demonstrates how to integrate and customize the **AuthPackage** in your ASP.NET Core application.

## 1. Basic Setup

### Install the Packages
Ensure you have all three modules referenced in your web project:
- `AuthPackage.Core`
- `AuthPackage.Infrastructure`
- `AuthPackage.Web`

### Register Services
In your `Program.cs`, use the fluent configuration to set up the authentication system.

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 1. Setup Database
builder.Services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// 2. Configure AuthPackage
builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    // JWT Settings
    options.Jwt.SecretKey = "your-32-character-secret-key-here";
    options.Jwt.Issuer = "YourApp";
    options.Jwt.Audience = "YourUsers";
    options.Jwt.ExpiryMinutes = 60;

    // Refresh Token Settings
    options.RefreshToken.ExpiryDays = 7;
    options.RefreshToken.RotateTokens = true;

    // Cookie Settings (Optional)
    options.Cookie.UseCookies = true;
    options.Cookie.HttpOnly = true;
});

var app = builder.Build();

// 3. Map Endpoints
app.MapAuthEndpoints<ApplicationUser>();

app.Run();
```

## 2. Advanced Usage

### Role-Based Authorization
The package automatically registers policies. You can use them in your controllers or Minimal APIs:

```csharp
[Authorize(Policy = "AdminOnly")]
app.MapGet("/admin/stats", () => Results.Ok("Secret Data"));

[Authorize(Policy = "AtLeastLevel2")]
app.MapPost("/moderator/delete", () => Results.Ok("Deleted"));
```

### Overriding Default Strategies
If you want to use a different hashing algorithm (e.g., Argon2 instead of the default BCrypt), simply register your implementation before calling `AddAuthPackage`.

```csharp
// Your custom implementation
public class MyArgon2Hasher : IPasswordHasher { ... }

// Registration
builder.Services.AddScoped<IPasswordHasher, MyArgon2Hasher>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

### Handling Events
You can hook into authentication events (Login Success, Login Failure, User Creation) by implementing `IAuthEventHandler`.

```csharp
public class MyAuthEvents : IAuthEventHandler
{
    public async Task OnLoginSuccessAsync(BaseAuthUser user)
    {
        Console.WriteLine($"User {user.Email} logged in!");
    }
    // ... implement other methods
}

builder.Services.AddScoped<IAuthEventHandler, MyAuthEvents>();
```

## 3. Minimal API Endpoints
The following endpoints are automatically exposed via `MapAuthEndpoints<TUser>()`:

| Endpoint | Method | Description |
| :--- | :--- | :--- |
| `/auth/register` | `POST` | Create a new user account |
| `/auth/login` | `POST` | Authenticate and get JWT/Refresh tokens |
| `/auth/refresh` | `POST` | Rotate tokens using a valid Refresh Token |
| `/auth/logout` | `POST` | Revoke the current token family |
