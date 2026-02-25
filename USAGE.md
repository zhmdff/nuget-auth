# Zhmdff.Auth — Usage Guide

> Step-by-step installation and configuration reference for `Zhmdff.Auth` in ASP.NET Core 8+.

---

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Installation](#2-installation)
3. [Database Setup](#3-database-setup)
4. [Service Registration](#4-service-registration)
   - [Minimal Setup](#41-minimal-setup)
   - [Full Configuration Reference](#42-full-configuration-reference)
5. [Middleware Pipeline](#5-middleware-pipeline)
6. [Mapping Auth Endpoints](#6-mapping-auth-endpoints)
7. [Running Migrations](#7-running-migrations)
8. [Configuration Options Reference](#8-configuration-options-reference)
   - [JWT](#jwt)
   - [Refresh Token](#refresh-token)
   - [Lockout](#lockout)
   - [Audit Logging](#audit-logging)
   - [Cookie](#cookie)
   - [Rate Limiting](#rate-limiting)
9. [Custom User Entity](#9-custom-user-entity)
10. [Custom DbContext](#10-custom-dbcontext)
11. [Overriding Default Strategies](#11-overriding-default-strategies)
    - [Password Hasher](#password-hasher)
    - [Token Generator](#token-generator)
    - [Lockout Policy](#lockout-policy)
12. [Hooking into Auth Events](#12-hooking-into-auth-events)
13. [Using Authorization Policies](#13-using-authorization-policies)
14. [API Endpoint Reference](#14-api-endpoint-reference)
15. [appsettings.json Example](#15-appsettingsjson-example)
16. [Complete Program.cs Example](#16-complete-programcs-example)
17. [Troubleshooting](#17-troubleshooting)

---

## 1. Prerequisites

Before installing the package, ensure your project meets the following requirements:

| Requirement | Details |
|---|---|
| .NET version | .NET 8.0 or later |
| Project type | ASP.NET Core Web Application (Minimal API or MVC) |
| Database | SQL Server or PostgreSQL |
| EF Core tools | Required only for running migrations |

Install EF Core CLI tools globally if you haven't already:

```bash
dotnet tool install --global dotnet-ef
```

---

## 2. Installation

Install the package via the .NET CLI:

```bash
dotnet add package Zhmdff.Auth
```

Or via the NuGet Package Manager in Visual Studio:

```
PM> Install-Package Zhmdff.Auth
```

This single package bundles all three internal layers — `AuthPackage.Core`, `AuthPackage.Infrastructure`, and `AuthPackage.Web`. No additional packages are required.

---

## 3. Database Setup

The package uses **Entity Framework Core** to manage its tables. You need to register a `DbContext` in your application.

### Option A — Use the built-in context (fastest)

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

// SQL Server
builder.Services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// PostgreSQL
builder.Services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
```

### Option B — Extend the context with your own tables

See [Section 10 — Custom DbContext](#10-custom-dbcontext).

---

## 4. Service Registration

### 4.1 Minimal Setup

The absolute minimum configuration to get things running:

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Web.Extensions;

builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    options.Jwt.SecretKey     = "your-32-character-secret-key-here";
    options.Jwt.Issuer        = "YourApp";
    options.Jwt.Audience      = "YourUsers";
    options.Jwt.ExpiryMinutes = 60;
});
```

This enables JWT auth, token rotation, account lockout, and audit logging with their default values.

---

### 4.2 Full Configuration Reference

```csharp
builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    // --- JWT ---
    options.Jwt.SecretKey     = builder.Configuration["Jwt:Secret"]!;
    options.Jwt.Issuer        = "YourApp";
    options.Jwt.Audience      = "YourUsers";
    options.Jwt.ExpiryMinutes = 60;

    // --- Refresh Token ---
    options.RefreshToken.ExpiryDays   = 7;
    options.RefreshToken.RotateTokens = true;

    // --- Account Lockout ---
    options.Lockout.MaxFailedAttempts = 5;
    options.Lockout.LockoutMinutes    = 15;

    // --- Audit Logging ---
    options.Audit.EnableAuditLogging = true;

    // --- Cookie Transport ---
    options.Cookie.UseCookies  = true;
    options.Cookie.CookieName  = "X-Refresh-Token";
    options.Cookie.HttpOnly    = true;
    options.Cookie.Secure      = !builder.Environment.IsDevelopment();
    options.Cookie.SameSite    = "Lax";

    // --- Rate Limiting ---
    options.RateLimit.EnableRateLimiting = true;
    options.RateLimit.PermitLimit        = 10;
    options.RateLimit.WindowSeconds      = 60;
    options.RateLimit.QueueLimit         = 0;
});
```

---

## 5. Middleware Pipeline

Add the required middleware **in this exact order** in your `Program.cs`:

```csharp
var app = builder.Build();

app.UseHttpsRedirection();

app.UseAuthentication();   // Must come before UseAuthorization
app.UseAuthorization();

app.UseRateLimiter();      // Only required if RateLimit.EnableRateLimiting = true
```

> If `EnableRateLimiting` is set to `false`, omit `app.UseRateLimiter()` entirely.

---

## 6. Mapping Auth Endpoints

After configuring the pipeline, register the auth routes:

```csharp
app.MapAuthEndpoints<ApplicationUser>();

app.Run();
```

This automatically exposes the following endpoints:

| Method | Endpoint | Description |
|---|---|---|
| POST | `/auth/register` | Register a new user |
| POST | `/auth/login` | Login and receive tokens |
| POST | `/auth/refresh` | Rotate refresh token |
| POST | `/auth/logout` | Revoke the active token family |

---

## 7. Running Migrations

After registering the `DbContext`, create and apply the EF Core migration to generate the database tables.

```bash
# Add the initial migration
dotnet ef migrations add InitAuth

# Apply the migration to the database
dotnet ef database update
```

The migration will create three tables: `Users`, `RefreshTokens`, and `AuditLogs`.

---

## 8. Configuration Options Reference

### JWT

| Property | Type | Default | Description |
|---|---|---|---|
| `SecretKey` | `string` | `""` | HMAC-SHA256 signing key. Use at least 32 characters. |
| `Issuer` | `string` | `""` | Token `iss` claim. Must match on validation. |
| `Audience` | `string` | `""` | Token `aud` claim. Must match on validation. |
| `ExpiryMinutes` | `int` | `60` | How long (in minutes) an access token is valid. |

---

### Refresh Token

| Property | Type | Default | Description |
|---|---|---|---|
| `ExpiryDays` | `int` | `7` | Days before a refresh token expires. |
| `RotateTokens` | `bool` | `true` | Issue a new token on each use and revoke the old one. |

---

### Lockout

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxFailedAttempts` | `int` | `5` | Failed login attempts before lockout triggers. |
| `LockoutMinutes` | `int` | `15` | Duration (in minutes) of the lockout period. |

---

### Audit Logging

| Property | Type | Default | Description |
|---|---|---|---|
| `EnableAuditLogging` | `bool` | `true` | When `false`, no audit entries are written to the database. |

---

### Cookie

| Property | Type | Default | Description |
|---|---|---|---|
| `UseCookies` | `bool` | `true` | Transport the refresh token via an HttpOnly cookie. |
| `CookieName` | `string` | `"RefreshToken"` | Name of the cookie. |
| `HttpOnly` | `bool` | `true` | Block JavaScript access to the cookie. |
| `Secure` | `bool` | `true` | Send the cookie only over HTTPS. Disable in development. |
| `SameSite` | `string` | `"Lax"` | SameSite policy: `"Lax"`, `"Strict"`, or `"None"`. |

---

### Rate Limiting

| Property | Type | Default | Description |
|---|---|---|---|
| `EnableRateLimiting` | `bool` | `true` | Toggle rate limiting on all auth endpoints. |
| `PermitLimit` | `int` | `10` | Requests allowed per window. |
| `WindowSeconds` | `int` | `60` | Length of each rate-limit window in seconds. |
| `QueueLimit` | `int` | `0` | Requests allowed to queue when limit is hit. `0` = reject immediately. |

---

## 9. Custom User Entity

Instead of using the built-in `ApplicationUser`, extend `BaseAuthUser` with your own properties:

```csharp
using AuthPackage.Core.Entities;

public class AppUser : BaseAuthUser
{
    public string? AvatarUrl   { get; set; }
    public string? Department  { get; set; }
    public bool    IsPremium   { get; set; }
}
```

Then substitute `AppUser` everywhere you see `ApplicationUser`:

```csharp
// DbContext
builder.Services.AddDbContext<AuthDbContext<AppUser>>(options =>
    options.UseSqlServer(connectionString));

// AuthPackage
builder.Services.AddAuthPackage<AppUser>(options => { ... });

// Endpoints
app.MapAuthEndpoints<AppUser>();
```

---

## 10. Custom DbContext

If you have your own application tables, extend `AuthDbContext` rather than registering a separate context:

```csharp
using AuthPackage.Infrastructure.Data;

public class AppDbContext : AuthDbContext<AppUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Order>   Orders   { get; set; }
    public DbSet<Product> Products { get; set; }
}
```

Register your context:

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
```

---

## 11. Overriding Default Strategies

All default implementations (password hashing, token generation, lockout) can be swapped out by registering your own implementation **before** calling `AddAuthPackage`. Because the library uses `TryAddScoped` internally, your registration takes precedence.

### Password Hasher

To replace BCrypt with Argon2 or any other algorithm:

```csharp
using AuthPackage.Core.Interfaces;

public class Argon2Hasher : IPasswordHasher
{
    public string HashPassword(string password)
    {
        // your Argon2 hashing logic
        return hashedValue;
    }

    public bool VerifyPassword(string password, string hash)
    {
        // your Argon2 verification logic
        return isValid;
    }
}

// Register BEFORE AddAuthPackage
builder.Services.AddScoped<IPasswordHasher, Argon2Hasher>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

### Token Generator

To customise JWT claims or the refresh token format:

```csharp
using AuthPackage.Core.Interfaces;

public class MyTokenGenerator : ITokenGenerator
{
    public string GenerateAccessToken(BaseAuthUser user, IEnumerable<Claim> additional)
    {
        // build and sign your JWT
        return jwtString;
    }

    public string GenerateRefreshToken()
    {
        // return a cryptographically random string
        return rawToken;
    }

    public string HashRefreshToken(string token)
    {
        // return SHA256 (or equivalent) hash of the raw token
        return hash;
    }
}

builder.Services.AddScoped<ITokenGenerator, MyTokenGenerator>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

### Lockout Policy

To apply stricter or more lenient lockout rules:

```csharp
using AuthPackage.Core.Interfaces;

public class StrictLockoutPolicy : ILockoutPolicy
{
    public bool IsLockedOut(BaseAuthUser user)
        => user.LockoutEnd > DateTime.UtcNow;

    public void RecordFailedAttempt(BaseAuthUser user)
    {
        user.FailedLoginAttempts++;
        if (user.FailedLoginAttempts >= 3)
            user.LockoutEnd = DateTime.UtcNow.AddHours(1);
    }

    public void ResetAttempts(BaseAuthUser user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
    }
}

builder.Services.AddScoped<ILockoutPolicy, StrictLockoutPolicy>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

## 12. Hooking into Auth Events

Implement `IAuthEventHandler` to react to login successes, login failures, and new user registrations. Common use cases include sending welcome emails, recording analytics, or pushing notifications.

```csharp
using AuthPackage.Core.Interfaces;

public class MyAuthEvents : IAuthEventHandler
{
    private readonly IEmailService _email;

    public MyAuthEvents(IEmailService email) => _email = email;

    public async Task OnUserCreatedAsync(BaseAuthUser user)
    {
        await _email.SendWelcomeEmailAsync(user.Email!);
    }

    public async Task OnLoginSuccessAsync(BaseAuthUser user)
    {
        Console.WriteLine($"[{DateTime.UtcNow:O}] Login OK — {user.Email}");
    }

    public async Task OnLoginFailureAsync(string identifier, string reason)
    {
        Console.WriteLine($"[{DateTime.UtcNow:O}] Login FAIL — {identifier}: {reason}");
    }
}

// Register BEFORE AddAuthPackage
builder.Services.AddScoped<IAuthEventHandler, MyAuthEvents>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

## 13. Using Authorization Policies

The following policies are registered automatically and are available immediately after calling `AddAuthPackage`:

| Policy | Requirement |
|---|---|
| `"AdminOnly"` | Role is `"Admin"` or `"SuperAdmin"` |
| `"SuperAdminOnly"` | Role is `"SuperAdmin"` |
| `"AtLeastLevel2"` | `AdminLevel` claim is `2`, `3`, `4`, or `5` |

### Minimal API

```csharp
app.MapGet("/admin/dashboard", () => Results.Ok("Admin Data"))
   .RequireAuthorization("AdminOnly");

app.MapPost("/system/reset", () => Results.Ok())
   .RequireAuthorization("SuperAdminOnly");

app.MapGet("/mod/tools", () => Results.Ok("Mod Data"))
   .RequireAuthorization("AtLeastLevel2");
```

### MVC Controller

```csharp
[Authorize(Policy = "AdminOnly")]
[HttpGet("/api/admin/settings")]
public IActionResult GetSettings() => Ok(new { setting = "value" });
```

---

## 14. API Endpoint Reference

### POST `/auth/register`

Creates a new user account. Does not issue tokens — the user must log in explicitly after registration.

**Request body:**
```json
{
  "identifier": "user@example.com",
  "password": "MySecurePassword123!",
  "fullName": "John Doe",
  "role": "User",
  "adminLevel": 0
}
```

- `identifier` — Email address, username, or phone number. Auto-detected.
- `role` — Optional. Defaults to `"User"`.
- `adminLevel` — Optional. Defaults to `0`.

**Success `200 OK`:**
```json
{
  "success": true,
  "user": { "id": 1, "email": "user@example.com", "role": "User" }
}
```

**Error `400 Bad Request`:**
```
"User already exists"
```

---

### POST `/auth/login`

Authenticates a user and issues an access token and refresh token.

**Request body:**
```json
{
  "identifier": "user@example.com",
  "password": "MySecurePassword123!"
}
```

**Success `200 OK`:**
```json
{
  "success": true,
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "base64rawtoken==",
  "user": { "id": 1, "email": "user@example.com", "role": "User" }
}
```

When `Cookie.UseCookies = true`, the refresh token is also set as an `HttpOnly` cookie automatically.

**Errors `400 Bad Request`:**
```
"Invalid credentials"
"Account is locked"
```

---

### POST `/auth/refresh`

Rotates the refresh token and issues a new access token. When cookies are enabled, the token is read from the cookie automatically. Otherwise, pass it in the body.

**Request body (non-cookie mode):**
```json
{
  "refreshToken": "base64rawtoken=="
}
```

**Success `200 OK`:**
```json
{
  "success": true,
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "newbase64rawtoken=="
}
```

**Errors `400 Bad Request`:**
```
"Refresh token missing"
"Invalid refresh token"
"User not found or inactive"
```

---

### POST `/auth/logout`

Revokes the current token family and clears the cookie. All sessions sharing the same login chain are invalidated simultaneously.

**Request body (non-cookie mode):**
```json
{
  "refreshToken": "base64rawtoken=="
}
```

**Success `200 OK`:** Empty body.

---

## 15. appsettings.json Example

Store sensitive values like the JWT secret in `appsettings.json` (or environment variables / secrets manager in production):

```json
{
  "ConnectionStrings": {
    "Default": "Server=localhost;Database=MyAppDb;Trusted_Connection=True;"
  },
  "Jwt": {
    "Secret": "your-very-long-and-secure-secret-key-at-least-32-chars",
    "Issuer": "MyApp",
    "Audience": "MyAppUsers"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

---

## 16. Complete Program.cs Example

A production-ready `Program.cs` combining all of the above:

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Web.Extensions;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Database ---
builder.Services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// --- (Optional) Custom strategies — register BEFORE AddAuthPackage ---
// builder.Services.AddScoped<IPasswordHasher, MyCustomHasher>();
// builder.Services.AddScoped<IAuthEventHandler, MyAuthEvents>();

// --- AuthPackage ---
builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    options.Jwt.SecretKey     = builder.Configuration["Jwt:Secret"]!;
    options.Jwt.Issuer        = builder.Configuration["Jwt:Issuer"]!;
    options.Jwt.Audience      = builder.Configuration["Jwt:Audience"]!;
    options.Jwt.ExpiryMinutes = 60;

    options.RefreshToken.ExpiryDays   = 7;
    options.RefreshToken.RotateTokens = true;

    options.Lockout.MaxFailedAttempts = 5;
    options.Lockout.LockoutMinutes    = 15;

    options.Audit.EnableAuditLogging = true;

    options.Cookie.UseCookies = true;
    options.Cookie.CookieName = "X-Refresh-Token";
    options.Cookie.HttpOnly   = true;
    options.Cookie.Secure     = !builder.Environment.IsDevelopment();
    options.Cookie.SameSite   = "Lax";

    options.RateLimit.EnableRateLimiting = true;
    options.RateLimit.PermitLimit        = 10;
    options.RateLimit.WindowSeconds      = 60;
    options.RateLimit.QueueLimit         = 0;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// --- Middleware ---
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// --- Auth routes ---
app.MapAuthEndpoints<ApplicationUser>();

// --- Your custom routes ---
app.MapGet("/profile", (HttpContext ctx) => Results.Ok("Your profile"))
   .RequireAuthorization();

app.MapGet("/admin/stats", () => Results.Ok("Admin stats"))
   .RequireAuthorization("AdminOnly");

app.Run();
```

---

## 17. Troubleshooting

### `401 Unauthorized` on protected endpoints

- Confirm `app.UseAuthentication()` is placed before `app.UseAuthorization()` in the middleware pipeline.
- Ensure the `Authorization: Bearer <token>` header is included in the request.
- Check that `Jwt:Secret`, `Issuer`, and `Audience` in your configuration match the values used when the token was issued.

---

### `429 Too Many Requests` on auth endpoints

Rate limiting is active. Either wait for the window to reset, or increase `PermitLimit` / `WindowSeconds` in your options. Set `EnableRateLimiting = false` to disable it entirely during development.

---

### Migrations fail or tables already exist

Run `dotnet ef migrations list` to check which migrations are already applied. If you are using a custom `DbContext` that inherits from `AuthDbContext`, make sure to pass the correct context type to `dotnet ef`:

```bash
dotnet ef migrations add InitAuth --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

### Refresh token always returns `"Invalid refresh token"`

- Verify `Cookie.UseCookies` matches how you are sending the token (cookie vs. body).
- If the endpoint is `/auth/refresh` and cookies are enabled, the token must arrive in the `X-Refresh-Token` (or whichever `CookieName` you configured) cookie.
- Check whether the token has already been rotated. Using an old token after rotation triggers family revocation.

---

### Account stays locked after the lockout period

The locked state is stored in the `LockoutEnd` column. If the database clock and the server clock differ, the comparison `LockoutEnd > DateTime.UtcNow` may behave unexpectedly. Ensure the database server is set to UTC.

---

> Built by [Mahmud Ahmadov](https://github.com/zhmdff) — [GitHub Repository](https://github.com/zhmdff/AuthPackage)
