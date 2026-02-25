# zhmdff Authentication — `Zhmdff.Auth`

> Production-ready, modular authentication library for ASP.NET Core 8+.
> One package. Zero boilerplate. Full control.

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth-blue)](https://www.nuget.org/packages/Zhmdff.Auth)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![Version](https://img.shields.io/badge/version-1.0.2-orange)](https://github.com/zhmdff/AuthPackage)

---

## Table of Contents

1. [Overview](#overview)
2. [Architecture](#architecture)
3. [Installation](#installation)
4. [Quick Start](#quick-start)
5. [Project Structure](#project-structure)
6. [Models (Entities)](#models-entities)
   - [BaseAuthUser](#baseauthuser)
   - [ApplicationUser](#applicationuser)
   - [RefreshToken](#refreshtoken)
   - [AuditLog](#auditlog)
7. [Configuration (Options)](#configuration-options)
   - [JwtOptions](#jwtoptions)
   - [RefreshTokenOptions](#refreshtokenoptions)
   - [LockoutOptions](#lockoutoptions)
   - [AuditOptions](#auditoptions)
   - [CookieOptions](#cookieoptions)
   - [RateLimitOptions](#ratelimitoptions)
8. [Interfaces (Contracts)](#interfaces-contracts)
   - [IAuthService](#iauthservice)
   - [IUserRepository](#iuserrepository)
   - [IRefreshTokenRepository](#irefreshtokenrepository)
   - [IAuditLogRepository](#iauditlogrepository)
   - [ITokenGenerator](#itokengenerator)
   - [IPasswordHasher](#ipasswordhasher)
   - [ILockoutPolicy](#ilockoutpolicy)
   - [IAuditLogger](#iauditlogger)
   - [IAuthEventHandler](#iautheventhandler)
9. [Services](#services)
   - [AuthService](#authservice)
   - [TokenCleanupService](#tokencleanupservice)
10. [Strategy Implementations](#strategy-implementations)
    - [TokenGenerator](#tokengenerator)
    - [BCryptPasswordHasher](#bcryptpasswordhasher)
    - [DefaultLockoutPolicy](#defaultlockoutpolicy)
    - [DefaultAuditLogger](#defaultauditlogger)
    - [DefaultAuthEventHandler](#defaultautheventhandler)
11. [Repositories](#repositories)
    - [UserRepository](#userrepository)
    - [RefreshTokenRepository](#refreshtokenrepository)
    - [AuditLogRepository](#auditlogrepository)
12. [Database Context](#database-context)
13. [API Endpoints (Controller Scheme)](#api-endpoints-controller-scheme)
14. [Authorization Policies](#authorization-policies)
15. [Rate Limiting](#rate-limiting)
16. [Dependency Injection Registration](#dependency-injection-registration)
17. [Advanced Usage](#advanced-usage)
    - [Custom User Entity](#custom-user-entity)
    - [Custom DbContext](#custom-dbcontext)
    - [Override Password Hasher](#override-password-hasher)
    - [Override Token Generator](#override-token-generator)
    - [Override Lockout Policy](#override-lockout-policy)
    - [Handling Auth Events](#handling-auth-events)
18. [Security Design](#security-design)
19. [Dependencies](#dependencies)
20. [License](#license)

---

## Overview

`Zhmdff.Auth` is a drop-in authentication library for ASP.NET Core that eliminates the need to write authentication infrastructure from scratch every time you start a new project. It covers the entire auth lifecycle:

- User **registration** and **login** with flexible identifiers (email, username, or phone number)
- **JWT access token** generation and validation
- Rotating **refresh token** management with token-family tracking and reuse detection
- **Account lockout** after configurable failed login attempts
- **Audit logging** of every authentication event
- HTTP**-Only cookie** support for secure refresh token transport
- Built-in **rate limiting** on auth endpoints
- **Background cleanup** of expired tokens
- Full **extensibility** — override any strategy with your own implementation

The library ships as a single consolidated NuGet package (`Zhmdff.Auth`) that internally bundles three layers: `AuthPackage.Core`, `AuthPackage.Infrastructure`, and `AuthPackage.Web`.

---

## Architecture

The library follows a clean, layered architecture based on the **Strategy** and **Repository** patterns.

```
┌───────────────────────────────────────────┐
│              AuthPackage.Web              │  ← DI wiring, Minimal API endpoints, Rate Limiting
├───────────────────────────────────────────┤
│         AuthPackage.Infrastructure        │  ← Concrete implementations (EF Core, BCrypt, JWT)
├───────────────────────────────────────────┤
│            AuthPackage.Core               │  ← Entities, Interfaces, Options (no dependencies)
└───────────────────────────────────────────┘
```

| Layer | Responsibility |
|---|---|
| `AuthPackage.Core` | Defines contracts. Pure C# — no framework dependencies. |
| `AuthPackage.Infrastructure` | Implements those contracts using EF Core, BCrypt, and System.IdentityModel. |
| `AuthPackage.Web` | Wires everything into the ASP.NET Core DI container and exposes Minimal API endpoints. |

---

## Installation

```bash
dotnet add package Zhmdff.Auth
```

This single package bundles all three layers. No additional packages are needed.

---

## Quick Start

### 1. Register the DbContext

```csharp
builder.Services.AddDbContext<AuthDbContext<ApplicationUser>>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
```

### 2. Register AuthPackage services

```csharp
using AuthPackage.Core.Entities;
using AuthPackage.Web.Extensions;

builder.Services.AddAuthPackage<ApplicationUser>(options =>
{
    options.Jwt.SecretKey  = builder.Configuration["Jwt:Secret"]!;
    options.Jwt.Issuer     = "YourApp";
    options.Jwt.Audience   = "YourUsers";
    options.Jwt.ExpiryMinutes = 60;

    options.RefreshToken.ExpiryDays    = 7;
    options.RefreshToken.RotateTokens  = true;

    options.Cookie.UseCookies  = true;
    options.Cookie.CookieName  = "X-Refresh-Token";
    options.Cookie.HttpOnly    = true;
    options.Cookie.Secure      = !builder.Environment.IsDevelopment();

    options.Lockout.MaxFailedAttempts = 5;
    options.Lockout.LockoutMinutes    = 15;

    options.Audit.EnableAuditLogging = true;
});
```

### 3. Add middleware and map endpoints

```csharp
var app = builder.Build();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();          // Required if rate limiting is enabled

app.MapAuthEndpoints<ApplicationUser>();

app.Run();
```

That is the entire setup. Your application now has `/auth/register`, `/auth/login`, `/auth/refresh`, and `/auth/logout` fully wired and ready.

---

## Project Structure

```
AuthPackage.slnx
└── src/
    ├── AuthPackage.Core/
    │   ├── Entities/
    │   │   ├── ApplicationUser.cs
    │   │   ├── RefreshToken.cs
    │   │   └── AuditLog.cs
    │   ├── Interfaces/
    │   │   ├── IAuthService.cs
    │   │   ├── IRepositories.cs
    │   │   └── IStrategyInterfaces.cs
    │   └── Options/
    │       └── AuthPackageOptions.cs
    │
    ├── AuthPackage.Infrastructure/
    │   ├── Data/
    │   │   └── AuthDbContext.cs
    │   ├── Repositories/
    │   │   ├── UserRepository.cs
    │   │   ├── RefreshTokenRepository.cs
    │   │   └── AuditLogRepository.cs
    │   ├── Services/
    │   │   ├── AuthService.cs
    │   │   └── TokenCleanupService.cs
    │   └── Strategies/
    │       ├── TokenGenerator.cs
    │       ├── BCryptPasswordHasher.cs
    │       ├── DefaultLockoutPolicy.cs
    │       ├── DefaultAuditLogger.cs
    │       └── DefaultAuthEventHandler.cs
    │
    └── AuthPackage.Web/
        └── Extensions/
            └── AuthPackageExtensions.cs
```

---

## Models (Entities)

All entities live in the `AuthPackage.Core.Entities` namespace.

---

### BaseAuthUser

`src/AuthPackage.Core/Entities/ApplicationUser.cs`

The abstract base class that your custom user entity must inherit from. It provides all fields required by the authentication system out of the box.

| Property | Type | Description |
|---|---|---|
| `Id` | `int` | Primary key (auto-incremented). |
| `PasswordHash` | `string` | BCrypt hash of the user's password. Max 500 chars. |
| `CreatedAt` | `DateTime` | UTC timestamp of account creation. Defaults to `DateTime.UtcNow`. |
| `IsActive` | `bool` | Soft-delete / account enable flag. Defaults to `true`. |
| `LastLoginAt` | `DateTime?` | UTC timestamp of the last successful login. |
| `FailedLoginAttempts` | `int` | Counter of consecutive failed logins. Resets on success. |
| `LockoutEnd` | `DateTime?` | UTC timestamp until the account is locked. `null` means unlocked. |
| `Email` | `string?` | Optional email address. Unique index (nullable filtered). Max 100 chars. |
| `Username` | `string?` | Optional username. Unique index (nullable filtered). Max 50 chars. |
| `PhoneNumber` | `string?` | Optional phone number. Unique index (nullable filtered). Max 20 chars. |
| `FullName` | `string?` | Optional display name. Max 100 chars. |
| `Role` | `string` | Authorization role string. Defaults to `"User"`. Max 50 chars. |
| `AdminLevel` | `int` | Numeric admin tier for fine-grained authorization. Defaults to `0`. |
| `RefreshTokens` | `ICollection<RefreshToken>` | Navigation property to all refresh tokens issued to this user. |

The `Identifier` concept is central to the library — users can authenticate using their email, username, OR phone number interchangeably. The service automatically detects which field was supplied.

---

### ApplicationUser

The default concrete user class shipped in the library. It extends `BaseAuthUser` with no additional properties.

```csharp
public class ApplicationUser : BaseAuthUser { }
```

You should **replace** or **extend** this with your own class in real projects:

```csharp
public class MyUser : BaseAuthUser
{
    public string? AvatarUrl { get; set; }
    public string? Bio { get; set; }
}
```

---

### RefreshToken

`src/AuthPackage.Core/Entities/RefreshToken.cs`

Stores a hashed refresh token entry in the database, including rotation and revocation tracking.

| Property | Type | Description |
|---|---|---|
| `Id` | `int` | Primary key. |
| `UserId` | `int` | Foreign key to the owning user. |
| `TokenHash` | `string` | **SHA256 hash** of the raw refresh token. Stored — never the raw value. Max 500. |
| `TokenFamily` | `string?` | A shared GUID grouping all tokens in one login session. Used for family-level revocation. Max 100. |
| `ReplacedByToken` | `string?` | Tracks what replaced this token on rotation. Set to `"ROTATED"` on normal rotation. Max 500. |
| `ExpiresAt` | `DateTime` | UTC expiry of this token. |
| `CreatedAt` | `DateTime` | UTC timestamp of creation. |
| `IsRevoked` | `bool` | Whether this token has been explicitly invalidated. |
| `RevokedAt` | `DateTime?` | UTC timestamp when it was revoked. |
| `IpAddress` | `string?` | IP of the client at time of issuance. Max 45 chars (supports IPv6). |
| `UserAgent` | `string?` | User-Agent string at time of issuance. Max 500 chars. |

> Security note: Only the SHA256 hash of the token is persisted. The raw token is returned to the client and never stored, preventing database breaches from exposing valid tokens.

---

### AuditLog

`src/AuthPackage.Core/Entities/AuditLog.cs`

An immutable record of every authentication action performed in the system.

| Property | Type | Description |
|---|---|---|
| `Id` | `int` | Primary key. |
| `UserId` | `int?` | The user this action is associated with (nullable for pre-auth events). |
| `Action` | `string` | Action name, e.g. `"Login"`, `"UserRegistration"`. Max 100 chars. |
| `EntityName` | `string?` | The entity type affected, e.g. `"User"`. Max 100 chars. |
| `EntityId` | `string?` | The string ID of the affected entity. |
| `OldValue` | `string?` | Previous state (JSON or descriptive string). |
| `NewValue` | `string?` | New state after the action. |
| `Timestamp` | `DateTime` | UTC timestamp of the event. Indexed for fast querying. |
| `IpAddress` | `string?` | Client IP address. Max 45 chars. |
| `UserAgent` | `string?` | Client User-Agent. Max 500 chars. |

---

## Configuration (Options)

All options are contained in `AuthPackageOptions` in the `AuthPackage.Core.Options` namespace. Pass them via the `AddAuthPackage<TUser>()` fluent action.

---

### JwtOptions

Controls how access tokens are generated and validated.

| Property | Type | Default | Description |
|---|---|---|---|
| `SecretKey` | `string` | `""` | **Required.** HMAC-SHA256 signing key. Use at least 32 characters. |
| `Issuer` | `string` | `""` | Token issuer claim (`iss`). Must match validation settings. |
| `Audience` | `string` | `""` | Token audience claim (`aud`). Must match validation settings. |
| `ExpiryMinutes` | `int` | `60` | How long (in minutes) an access token is valid. |

---

### RefreshTokenOptions

Controls the lifecycle and rotation behavior of refresh tokens.

| Property | Type | Default | Description |
|---|---|---|---|
| `ExpiryDays` | `int` | `7` | How many days a refresh token remains valid. |
| `RotateTokens` | `bool` | `true` | When `true`, every use of a refresh token issues a new one and revokes the old. |

---

### LockoutOptions

Controls brute-force protection via account lockout.

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxFailedAttempts` | `int` | `5` | Number of consecutive failed logins before the account is locked. |
| `LockoutMinutes` | `int` | `15` | How long (in minutes) the account stays locked after hitting the threshold. |

---

### AuditOptions

Controls whether authentication events are persisted to the database.

| Property | Type | Default | Description |
|---|---|---|---|
| `EnableAuditLogging` | `bool` | `true` | When `false`, the `DefaultAuditLogger` becomes a no-op. |

---

### CookieOptions

Controls how the refresh token is transported via HTTP cookies.

| Property | Type | Default | Description |
|---|---|---|---|
| `UseCookies` | `bool` | `true` | When `true`, the refresh token is set as an `HttpOnly` cookie instead of (or in addition to) the JSON body. |
| `CookieName` | `string` | `"RefreshToken"` | The name of the cookie. |
| `HttpOnly` | `bool` | `true` | Set the `HttpOnly` flag — prevents JavaScript access. |
| `Secure` | `bool` | `true` | Set the `Secure` flag — cookie only sent over HTTPS. |
| `SameSite` | `string` | `"Lax"` | SameSite policy: `"Lax"`, `"Strict"`, or `"None"`. |

---

### RateLimitOptions

Controls request-rate limiting on auth endpoints using a fixed-window limiter.

| Property | Type | Default | Description |
|---|---|---|---|
| `EnableRateLimiting` | `bool` | `true` | Toggles rate limiting on/off entirely. |
| `PermitLimit` | `int` | `10` | Maximum number of requests allowed per window. |
| `WindowSeconds` | `int` | `60` | Duration (in seconds) of each rate-limit window. |
| `QueueLimit` | `int` | `0` | Number of requests that can queue when the limit is hit. `0` = reject immediately. |

---

## Interfaces (Contracts)

Defined in `AuthPackage.Core.Interfaces`. These are the extensibility points — you can swap any default implementation by registering your own before calling `AddAuthPackage`.

---

### IAuthService

`src/AuthPackage.Core/Interfaces/IAuthService.cs`

The main service contract that the Minimal API endpoints call.

```csharp
public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task LogoutAsync(string refreshToken);
}
```

**Supporting records:**

| Type | Properties | Description |
|---|---|---|
| `RegisterRequest` | `Identifier`, `Password`, `FullName?`, `Role?`, `AdminLevel` | Payload for new user registration. |
| `LoginRequest` | `Identifier`, `Password` | Login payload. Identifier can be email, username, or phone. |
| `RequestMetadata` | `IpAddress?`, `UserAgent?` | Contextual info from the HTTP request, used for token and audit records. |
| `AuthResult` | `Success`, `AccessToken?`, `RefreshToken?`, `ErrorMessage?`, `User?` | Unified response from all auth operations. |

---

### IUserRepository

`src/AuthPackage.Core/Interfaces/IRepositories.cs`

Generic repository for user CRUD operations.

```csharp
public interface IUserRepository<TUser> where TUser : BaseAuthUser
{
    Task<TUser?> GetByIdAsync(int id);
    Task<TUser?> GetByEmailAsync(string email);
    Task<TUser?> GetByUsernameAsync(string username);
    Task<TUser?> GetByPhoneNumberAsync(string phoneNumber);
    Task<TUser?> GetByIdentifierAsync(string identifier);  // Checks email OR username OR phone
    Task<TUser>  CreateAsync(TUser user);
    Task         UpdateAsync(TUser user);
    Task         DeleteAsync(int id);
}
```

---

### IRefreshTokenRepository

Repository for refresh token lifecycle management.

```csharp
public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash);
    Task<IEnumerable<RefreshToken>> GetActiveTokensByFamilyAsync(string tokenFamily);
    Task CreateAsync(RefreshToken token);
    Task UpdateAsync(RefreshToken token);
    Task RevokeFamilyAsync(string tokenFamily);       // Revokes ALL tokens in a session family
    Task DeleteExpiredAsync(DateTime before);          // Used by the cleanup service
}
```

---

### IAuditLogRepository

Repository for writing and querying audit records.

```csharp
public interface IAuditLogRepository
{
    Task CreateAsync(AuditLog log);
    Task<IEnumerable<AuditLog>> GetByUserIdAsync(int userId);
}
```

---

### ITokenGenerator

Strategy interface for JWT and refresh token generation.

```csharp
public interface ITokenGenerator
{
    string GenerateAccessToken(BaseAuthUser user, IEnumerable<Claim> additionalClaims);
    string GenerateRefreshToken();         // Generates a cryptographically random token
    string HashRefreshToken(string token); // SHA256 hash for storage
}
```

---

### IPasswordHasher

Strategy interface for password hashing and verification.

```csharp
public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}
```

---

### ILockoutPolicy

Strategy interface for brute-force protection rules.

```csharp
public interface ILockoutPolicy
{
    bool IsLockedOut(BaseAuthUser user);
    void RecordFailedAttempt(BaseAuthUser user);
    void ResetAttempts(BaseAuthUser user);
}
```

---

### IAuditLogger

Strategy interface for recording auth events.

```csharp
public interface IAuditLogger
{
    Task LogAsync(
        string action,
        string? entityName  = null,
        string? entityId    = null,
        string? oldValue    = null,
        string? newValue    = null,
        int?    userId      = null,
        string? ipAddress   = null,
        string? userAgent   = null
    );
}
```

---

### IAuthEventHandler

Strategy interface for hooking into auth lifecycle events. Useful for integrations with notification systems, analytics, etc.

```csharp
public interface IAuthEventHandler
{
    Task OnLoginSuccessAsync(BaseAuthUser user);
    Task OnLoginFailureAsync(string identifier, string reason);
    Task OnUserCreatedAsync(BaseAuthUser user);
}
```

---

## Services

### AuthService

`src/AuthPackage.Infrastructure/Services/AuthService.cs`

The core implementation of `IAuthService<TUser>`. Orchestrates all auth operations using the injected strategy and repository dependencies. All multi-step operations run inside **explicit database transactions** to guarantee data integrity.

#### RegisterAsync

1. Checks if a user with the given identifier already exists.
2. Creates a new `TUser` instance, hashing the password via `IPasswordHasher`.
3. Starts a DB transaction.
4. Persists the user, writes an audit log entry (`"UserRegistration"`), and fires `IAuthEventHandler.OnUserCreatedAsync`.
5. Commits the transaction.
6. Returns `AuthResult { Success = true, User = newUser }`.

#### LoginAsync

1. Looks up the user by identifier (email / username / phone).
2. Checks if the account is locked via `ILockoutPolicy.IsLockedOut`.
3. Verifies the password via `IPasswordHasher.VerifyPassword`.
4. On failure: records the failed attempt, fires `OnLoginFailureAsync`.
5. On success: resets lockout, updates `LastLoginAt`, creates a new `RefreshToken` with a fresh `TokenFamily` GUID.
6. Starts a DB transaction: persists the refresh token, updates the user, writes an audit log entry (`"Login"`), fires `OnLoginSuccessAsync`.
7. Commits, then generates and returns the JWT access token alongside the raw refresh token.

#### RefreshTokenAsync

1. Hashes the incoming raw token and looks it up in the database.
2. If the token is already revoked or expired, the entire token **family is revoked** (reuse-attack detection). Returns an error.
3. Loads the associated user. Rejects if the user is inactive.
4. Marks the old token as revoked (`IsRevoked = true`, `RevokedAt = now`, `ReplacedByToken = "ROTATED"`).
5. Creates a new `RefreshToken` in the same `TokenFamily`.
6. Commits the swap in a single transaction.
7. Returns a new access token and the new raw refresh token.

#### LogoutAsync

1. Hashes the incoming raw refresh token and finds the record.
2. Revokes the entire `TokenFamily` — all sessions for that login chain are invalidated in one call.
3. The cookie (if in use) is deleted by the endpoint layer.

---

### TokenCleanupService

`src/AuthPackage.Infrastructure/Services/TokenCleanupService.cs`

A `BackgroundService` (hosted service) that runs every **24 hours** and purges expired or revoked refresh tokens older than 30 days from the database. Registered automatically by `AddAuthPackage`.

```
Interval:         Every 24 hours
Cleanup target:   RefreshTokens where ExpiresAt < (now - 30 days) OR IsRevoked = true
```

This prevents unbounded growth of the `RefreshTokens` table over time.

---

## Strategy Implementations

### TokenGenerator

`src/AuthPackage.Infrastructure/Strategies/TokenGenerator.cs`

Default implementation of `ITokenGenerator`.

**Access Token Claims** included in every JWT:

| Claim | Source |
|---|---|
| `NameIdentifier` | `user.Id.ToString()` |
| `Email` | `user.Email` |
| `Name` | `user.Username ?? user.FullName` |
| `Role` | `user.Role` |
| `AdminLevel` | `user.AdminLevel.ToString()` |
| Additional claims | Passed via `additionalClaims` parameter |

**Refresh Token Generation:** Fills 64 cryptographically random bytes via `RandomNumberGenerator.Create()` and returns a Base64 string.

**Refresh Token Hashing:** SHA256 over the UTF-8 bytes of the raw token, returned as Base64.

Algorithm used for JWT signing: **HMAC-SHA256** (`SecurityAlgorithms.HmacSha256`).

---

### BCryptPasswordHasher

`src/AuthPackage.Infrastructure/Strategies/BCryptPasswordHasher.cs`

Default implementation of `IPasswordHasher` using the `BCrypt.Net-Next` library.

- **Hashing:** `BCrypt.Net.BCrypt.HashPassword(password)` — automatically generates a salt and applies the adaptive cost factor.
- **Verification:** `BCrypt.Net.BCrypt.Verify(password, hash)` wrapped in a try-catch to safely return `false` on malformed hashes.

---

### DefaultLockoutPolicy

`src/AuthPackage.Infrastructure/Strategies/DefaultLockoutPolicy.cs`

Default implementation of `ILockoutPolicy` driven by `LockoutOptions`.

| Method | Behavior |
|---|---|
| `IsLockedOut` | Returns `true` if `LockoutEnd > DateTime.UtcNow`. |
| `RecordFailedAttempt` | Increments `FailedLoginAttempts`. If `>= MaxFailedAttempts`, sets `LockoutEnd = now + LockoutMinutes`. |
| `ResetAttempts` | Sets `FailedLoginAttempts = 0` and clears `LockoutEnd`. Called on successful login. |

---

### DefaultAuditLogger

`src/AuthPackage.Infrastructure/Strategies/DefaultAuditLogger.cs`

Default implementation of `IAuditLogger`. When `AuditOptions.EnableAuditLogging` is `false`, the method returns immediately without writing anything. Otherwise, creates an `AuditLog` record and persists it via `IAuditLogRepository`.

---

### DefaultAuthEventHandler

`src/AuthPackage.Infrastructure/Strategies/DefaultAuthEventHandler.cs`

A no-op implementation of `IAuthEventHandler`. All three methods return `Task.CompletedTask`. Replace this by registering your own implementation before calling `AddAuthPackage`.

---

## Repositories

### UserRepository

`src/AuthPackage.Infrastructure/Repositories/UserRepository.cs`

Generic EF Core repository implementing `IUserRepository<TUser>`.

| Method | EF Core Operation |
|---|---|
| `GetByIdAsync` | `_context.Users.FindAsync(id)` |
| `GetByEmailAsync` | `FirstOrDefaultAsync(u => u.Email == email)` |
| `GetByUsernameAsync` | `FirstOrDefaultAsync(u => u.Username == username)` |
| `GetByPhoneNumberAsync` | `FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber)` |
| `GetByIdentifierAsync` | OR query across `Email`, `Username`, and `PhoneNumber` |
| `CreateAsync` | `_context.Users.Add(user)` |
| `UpdateAsync` | `_context.Users.Update(user)` |
| `DeleteAsync` | Fetch then `_context.Users.Remove(user)` |

All methods are `virtual` — you can override any of them by subclassing `UserRepository<TUser>`.

---

### RefreshTokenRepository

`src/AuthPackage.Infrastructure/Repositories/RefreshTokenRepository.cs`

EF Core implementation of `IRefreshTokenRepository`.

| Method | Description |
|---|---|
| `GetByHashAsync` | Finds a token by its SHA256 hash. |
| `GetActiveTokensByFamilyAsync` | Returns non-revoked, non-expired tokens sharing a `TokenFamily`. |
| `CreateAsync` | Adds a token to the context. |
| `UpdateAsync` | Marks a token as updated (e.g., revoked). |
| `RevokeFamilyAsync` | Sets `IsRevoked = true` and `RevokedAt = now` on all tokens in a family. |
| `DeleteExpiredAsync` | Removes tokens that expired before the given date or are already revoked. |

---

### AuditLogRepository

`src/AuthPackage.Infrastructure/Repositories/AuditLogRepository.cs`

EF Core implementation of `IAuditLogRepository`.

| Method | Description |
|---|---|
| `CreateAsync` | Appends a new `AuditLog` row. |
| `GetByUserIdAsync` | Returns all audit entries for a user, ordered by `Timestamp` descending. |

---

## Database Context

`src/AuthPackage.Infrastructure/Data/AuthDbContext.cs`

A generic EF Core `DbContext` that manages all authentication-related tables.

```csharp
public class AuthDbContext<TUser> : DbContext where TUser : BaseAuthUser
```

**DbSets:**

| Property | Table | Description |
|---|---|---|
| `Users` | `Users` (or mapped to your TUser entity name) | All registered users. |
| `RefreshTokens` | `RefreshTokens` | All issued refresh token records. |
| `AuditLogs` | `AuditLogs` | All audit trail entries. |

**Automatic Indexes created by `OnModelCreating`:**

| Table | Column | Type |
|---|---|---|
| Users | `Email` | Unique (nullable-filtered) |
| Users | `Username` | Unique (nullable-filtered) |
| Users | `PhoneNumber` | Unique (nullable-filtered) |
| RefreshTokens | `TokenHash` | Unique |
| RefreshTokens | `TokenFamily` | Non-unique (for family queries) |
| AuditLogs | `Timestamp` | Non-unique (for date-range queries) |
| AuditLogs | `UserId` | Non-unique (for user-specific queries) |

**Extending the context:**

```csharp
public class AppDbContext : AuthDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product> Products { get; set; }
}
```

---

## API Endpoints (Controller Scheme)

Mapped by calling `app.MapAuthEndpoints<TUser>()`. All endpoints are grouped under the `/auth` prefix and decorated with `[AllowAnonymous]`. Rate limiting (`"AuthPolicy"`) is applied to the group automatically when enabled.

---

### POST `/auth/register`

Creates a new user account.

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

- `identifier` — Email, username, or phone number. Auto-detected.
- `role` — Optional. Defaults to `"User"`.
- `adminLevel` — Optional. Defaults to `0`.

**Success response (`200 OK`):**
```json
{
  "success": true,
  "accessToken": null,
  "refreshToken": null,
  "user": { ... }
}
```

If cookies are enabled, no refresh token is set on registration (access is not granted — the user must log in).

**Error response (`400 Bad Request`):**
```
"User already exists"
```

---

### POST `/auth/login`

Authenticates a user and issues tokens.

**Request body:**
```json
{
  "identifier": "user@example.com",
  "password": "MySecurePassword123!"
}
```

**Success response (`200 OK`):**
```json
{
  "success": true,
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "base64rawtoken==",
  "user": { "id": 1, "email": "user@example.com", "role": "User", ... }
}
```

If `Cookie.UseCookies = true`: the `refreshToken` field in the JSON body is **still returned**, AND an `HttpOnly` cookie is set automatically.

**Error responses (`400 Bad Request`):**
```
"Invalid credentials"
"Account is locked"
```

---

### POST `/auth/refresh`

Rotates a refresh token and issues a new access token.

Token is read from the cookie first (if `UseCookies = true`), then falls back to reading the JSON body.

**Request body (when not using cookies):**
```json
{
  "refreshToken": "base64rawtoken=="
}
```

**Success response (`200 OK`):**
```json
{
  "success": true,
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "newbase64rawtoken==",
  "user": { ... }
}
```

The old refresh token is immediately revoked. If a revoked or expired token is used, the entire token family is revoked (reuse attack protection).

**Error responses (`400 Bad Request`):**
```
"Refresh token missing"
"Invalid refresh token"
"User not found or inactive"
```

---

### POST `/auth/logout`

Revokes all tokens in the current session family and clears the cookie.

Token is read from the cookie first, then falls back to the JSON body.

**Request body (when not using cookies):**
```json
{
  "refreshToken": "base64rawtoken=="
}
```

**Success response (`200 OK`):** Empty body.

The entire `TokenFamily` group is revoked — any other devices using the same session chain are also logged out.

---

## Authorization Policies

The following policies are pre-registered and available immediately after calling `AddAuthPackage`:

| Policy Name | Requirement | Example Use Case |
|---|---|---|
| `"AdminOnly"` | Role must be `"Admin"` or `"SuperAdmin"` | Admin dashboard, management endpoints |
| `"SuperAdminOnly"` | Role must be `"SuperAdmin"` | System configuration, critical operations |
| `"AtLeastLevel2"` | `AdminLevel` claim must be `"2"`, `"3"`, `"4"`, or `"5"` | Moderator-level access |

**Usage in Minimal APIs:**
```csharp
app.MapGet("/admin/stats", () => "Secret Stats")
   .RequireAuthorization("AdminOnly");

app.MapPost("/system/shutdown", () => "Shutdown triggered")
   .RequireAuthorization("SuperAdminOnly");

app.MapGet("/mod/tools", () => "Mod Tools")
   .RequireAuthorization("AtLeastLevel2");
```

**Usage in MVC Controllers:**
```csharp
[Authorize(Policy = "AdminOnly")]
[HttpGet("/api/settings")]
public IActionResult GetSettings() => Ok(new { setting = "value" });
```

---

## Rate Limiting

Uses ASP.NET Core's built-in **Fixed Window Rate Limiter** under the policy name `"AuthPolicy"`.

Default behavior (configurable via `RateLimitOptions`):
- 10 requests per 60-second window per client
- Excess requests receive HTTP `429 Too Many Requests`
- Queue limit is `0` (no queuing — reject immediately)

Requirements:
- Call `app.UseRateLimiter()` in your middleware pipeline.
- Do **not** call this if `EnableRateLimiting = false`.

---

## Dependency Injection Registration

`AddAuthPackage<TUser>()` registers the following services. All registrations use `TryAdd*`, which means they will be **skipped** if you've already registered your own implementation — giving you full control to override any piece.

| Interface | Default Implementation | Lifetime |
|---|---|---|
| `IUserRepository<TUser>` | `UserRepository<TUser>` | Scoped |
| `IRefreshTokenRepository` | `RefreshTokenRepository<TUser>` | Scoped |
| `IAuditLogRepository` | `AuditLogRepository<TUser>` | Scoped |
| `ITokenGenerator` | `TokenGenerator` | Scoped |
| `IPasswordHasher` | `BCryptPasswordHasher` | Scoped |
| `ILockoutPolicy` | `DefaultLockoutPolicy` | Scoped |
| `IAuditLogger` | `DefaultAuditLogger` | Scoped |
| `IAuthEventHandler` | `DefaultAuthEventHandler` | Scoped |
| `IAuthService<TUser>` | `AuthService<TUser>` | Scoped |
| `TokenCleanupService<TUser>` | *(BackgroundService)* | Hosted |

JWT Bearer authentication middleware and the authorization policies are also configured automatically.

---

## Advanced Usage

### Custom User Entity

```csharp
public class AppUser : BaseAuthUser
{
    public string? AvatarUrl { get; set; }
    public string? Department { get; set; }
    public bool IsPremium { get; set; }
}

// Registration
builder.Services.AddDbContext<AuthDbContext<AppUser>>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddAuthPackage<AppUser>(options => { ... });
app.MapAuthEndpoints<AppUser>();
```

---

### Custom DbContext

Add your own tables while keeping all auth tables:

```csharp
public class AppDbContext : AuthDbContext<AppUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Order> Orders { get; set; }
    public DbSet<Product> Products { get; set; }
}

// Register your context instead:
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
// NOTE: AuthDbContext<AppUser> must also be registered separately so the
// library can resolve it. Inherit from it in your context to satisfy this.
```

---

### Override Password Hasher

Register your implementation **before** calling `AddAuthPackage`. Because the library uses `TryAddScoped`, your registration wins.

```csharp
public class Argon2Hasher : IPasswordHasher
{
    public string HashPassword(string password) { /* Argon2 logic */ }
    public bool VerifyPassword(string password, string hash) { /* verify */ }
}

builder.Services.AddScoped<IPasswordHasher, Argon2Hasher>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

### Override Token Generator

```csharp
public class MyTokenGenerator : ITokenGenerator
{
    public string GenerateAccessToken(BaseAuthUser user, IEnumerable<Claim> additional) { ... }
    public string GenerateRefreshToken() { ... }
    public string HashRefreshToken(string token) { ... }
}

builder.Services.AddScoped<ITokenGenerator, MyTokenGenerator>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

### Override Lockout Policy

```csharp
public class StrictLockoutPolicy : ILockoutPolicy
{
    public bool IsLockedOut(BaseAuthUser user) => user.LockoutEnd > DateTime.UtcNow;
    public void RecordFailedAttempt(BaseAuthUser user)
    {
        user.FailedLoginAttempts++;
        if (user.FailedLoginAttempts >= 3)   // Lock after only 3 attempts
            user.LockoutEnd = DateTime.UtcNow.AddHours(1); // Lock for 1 hour
    }
    public void ResetAttempts(BaseAuthUser user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
    }
}

builder.Services.AddScoped<ILockoutPolicy, StrictLockoutPolicy>();
```

---

### Handling Auth Events

Use events to send welcome emails, push notifications, or record analytics:

```csharp
public class MyAuthEvents : IAuthEventHandler
{
    private readonly IEmailService _email;

    public MyAuthEvents(IEmailService email) => _email = email;

    public async Task OnUserCreatedAsync(BaseAuthUser user)
    {
        await _email.SendWelcomeAsync(user.Email!);
    }

    public async Task OnLoginSuccessAsync(BaseAuthUser user)
    {
        Console.WriteLine($"[{DateTime.UtcNow}] Login OK: {user.Email}");
    }

    public async Task OnLoginFailureAsync(string identifier, string reason)
    {
        Console.WriteLine($"[{DateTime.UtcNow}] Login FAIL: {identifier} — {reason}");
    }
}

builder.Services.AddScoped<IAuthEventHandler, MyAuthEvents>();
builder.Services.AddAuthPackage<ApplicationUser>(options => { ... });
```

---

## Security Design

| Threat | Mitigation |
|---|---|
| Password exposure | BCrypt hashing with automatic salt. Raw password never stored. |
| Refresh token theft via database breach | Only SHA256 hashes stored. Raw tokens are never persisted. |
| Refresh token reuse (session hijack) | Token families: if a revoked token is presented, the entire family is immediately revoked. |
| Brute-force login attacks | `DefaultLockoutPolicy` + configurable Fixed Window rate limiting on all auth endpoints. |
| XSS-based token theft | `HttpOnly` cookie mode prevents JavaScript from reading the refresh token. |
| CSRF attacks | `SameSite=Lax` (default) cookie policy blocks cross-site requests. |
| Expired token accumulation | `TokenCleanupService` runs every 24 hours to purge stale records. |
| Data corruption on multi-step auth operations | All multi-step DB operations (login, register, refresh) run inside explicit transactions. |

---

## Dependencies

| Package | Version | Purpose |
|---|---|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.12 | JWT middleware and validation |
| `Microsoft.EntityFrameworkCore` | 8.0.12 | ORM and `DbContext` |
| `Microsoft.EntityFrameworkCore.SqlServer` | 8.0.12 | SQL Server provider |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 8.0.11 | PostgreSQL provider |
| `BCrypt.Net-Next` | 4.0.3 | Password hashing |
| `Microsoft.IdentityModel.Tokens` | 7.6.3 | JWT token signing and verification |
| `Microsoft.Extensions.Options` | 8.0.2 | Options pattern (`IOptions<T>`) |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 8.0.2 | DI container abstractions |

Target Framework: **.NET 8.0**

---

## License

MIT — see [LICENSE](LICENSE) for details.

---

> Built by [Mahmud Ahmadov](https://github.com/zhmdff) · [GitHub Repository](https://github.com/zhmdff/AuthPackage)
