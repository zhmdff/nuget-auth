# Usage Guide: zhmdff.Auth

This guide covers how to expose authentication endpoints and secure your web application using the consolidated **zhmdff.Auth** package.

## 1. Full Integration Example

In your `Program.cs`:

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Web.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 1. Dependency Injection
builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    options.Jwt.SecretKey = builder.Configuration["Jwt:Secret"];
    options.Jwt.Issuer = "YourApp";
    options.Jwt.Audience = "YourUsers";

    // Enable HttpOnly cookies for Refresh Tokens
    options.Cookie.UseCookies = true;
    options.Cookie.CookieName = "X-Refresh-Token";
});

var app = builder.Build();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// 2. Map Minimal API Endpoints
app.MapAuthEndpoints<ApplicationUser>();

app.Run();
```

## 2. API Endpoints Map

By calling `app.MapAuthEndpoints<TUser>()`, your application will automatically host:

| Route            | Method | Payload           | Description                                                |
| :--------------- | :----- | :---------------- | :--------------------------------------------------------- |
| `/auth/register` | `POST` | `RegisterRequest` | Registers a new user.                                      |
| `/auth/login`    | `POST` | `LoginRequest`    | Returns AccessToken (JSON) and RefreshToken (Cookie/JSON). |
| `/auth/refresh`  | `POST` | `RefreshRequest`  | Rotates the tokens. Uses cookie if enabled.                |
| `/auth/logout`   | `POST` | `LogoutRequest`   | Revokes the token family and clears the cookie.            |

## 3. Securing Your Own APIs

The package provides several pre-configured policies based on the `Role` and `AdminLevel` properties in your User entity.

### Using Attributes

```csharp
[Authorize(Policy = "AdminOnly")]
[HttpGet("/api/settings")]
public IActionResult GetSettings() => Ok();
```

### Using Minimal API

```csharp
app.MapGet("/api/dashboard", () => "Admin Area")
   .RequireAuthorization("AdminOnly");

app.MapPost("/api/system/shutdown", () => "Done")
   .RequireAuthorization("SuperAdminOnly");

app.MapGet("/api/mod/tools", () => "Moderator Level 2+")
   .RequireAuthorization("AtLeastLevel2");
```

## 4. Customizing Cookies

You can fine-tune cookie behavior for different environments (Development vs Production):

```csharp
options.Cookie.Secure = !builder.Environment.IsDevelopment();
options.Cookie.SameSite = "Strict";
options.Cookie.HttpOnly = true;
```
