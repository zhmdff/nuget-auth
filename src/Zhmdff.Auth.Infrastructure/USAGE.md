# Zhmdff.Auth.Infrastructure — Implementation Guide

## 🗄 Database Configuration

The infrastructure supports two primary providers out of the box. Selection is driven by the `AUTH_DB_PROVIDER` environment variable.

### PostgreSQL (Recommended)
```env
AUTH_DB_PROVIDER=postgres
AUTH_DB_CONNECTION_STRING=Host=...;Database=...;Username=...;Password=...
```

### SQL Server
```env
AUTH_DB_PROVIDER=mssql
AUTH_DB_CONNECTION_STRING=Server=...;Database=...;Trusted_Connection=True;
```

---

## 🛡 Security Logic

### Refresh Token Rotation
The `AuthService` implements **Refresh Token Rotation**. When a client refreshes an access token:
1.  The provided Refresh Token is hashed and matched in the DB.
2.  If it is already `IsRevoked`, the system detects a **Replay Attack**.
3.  The system revokes all tokens sharing the same `TokenFamily`, killing all active sessions for that user path.
4.  If valid, the old token marks as revoked, and a new one is issued.

### Password Hashing
Uses `BCryptPasswordHasher` which implements the *PBKDF2* algorithm with salt. Secure against rainbow tables and brute force.

---

## 🧹 Maintenance (Token Cleanup)

The `TokenCleanupService` is a background worker bundled in this project.
*   **Interval**: Runs every 24 hours.
*   **Target**: Purges `RefreshTokens` where `ExpiresAt` is older than 30 days or `IsRevoked` is true.
*   **Benefit**: Keeps your database lean and performant even with millions of sessions.

---

## 📝 Custom Repositories

You can override any repository by inheriting and re-registering:

```csharp
public class MyUserRepository : UserRepository<ApplicationUser> {
    public override async Task<ApplicationUser> CreateAsync(ApplicationUser user) {
        // Custom creation logic (e.g., set default avatar)
        return await base.CreateAsync(user);
    }
}

// In Program.cs
builder.Services.AddScoped<IUserRepository<ApplicationUser>, MyUserRepository>();
```

---

## ⚠️ Start-up Validation

On application boot, `EnvStartupValidator` executes a series of checks. If mandatory variables (Keys, Connection Strings) are missing, it throws an `InvalidOperationException` with a detailed list of missing keys.

> [!IMPORTANT]
> This "fail-fast" behavior prevents your app from running in an insecure or misconfigured state.
