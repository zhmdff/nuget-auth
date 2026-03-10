# Zhmdff.Auth.Core — Technical Reference v2.0.0

## 📦 Entity Deep Dive

### `BaseAuthUser`
The core identity object. Extend this to add your application's domain fields.

```csharp
public abstract class BaseAuthUser {
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string UserName { get; set; }
    public string PasswordHash { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // ... metadata for lockout and verification
}
```

| Security Flag | Description |
| :--- | :--- |
| `IsActive` | If `false`, login is immediately rejected. Used for manual bans. |
| `IsDeleted` | If `true`, the user is soft-deleted. Bypasses all queries. |
| `LockoutEnd` | UTC timestamp until which login is blocked due to failed attempts. |

---

## 🛠 Strategy Interfaces

Implement these to customize the core engine:

### `IPasswordHasher`
```csharp
public interface IPasswordHasher {
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}
```

### `ITokenGenerator`
```csharp
public interface ITokenGenerator {
    string GenerateAccessToken(BaseAuthUser user, ...);
    string GenerateRefreshToken();
    string HashRefreshToken(string token);
}
```

### `IUserClaimsEnricher`
*New in v2.0.0*: Inject custom claims into the JWT without modifying the internal `AuthService`.

---

## ⚙️ Configuration Schema

All settings live in `AuthPackageOptions`. Use the following structure for `appsettings.json`:

```json
{
  "AuthPackage": {
    "Jwt": {
      "SecretKey": "...",
      "Issuer": "...",
      "Audience": "...",
      "ExpiryMinutes": 60
    },
    "RefreshToken": {
      "ExpiryDays": 7,
      "RotateTokens": true
    },
    "Lockout": {
      "MaxFailedAttempts": 5,
      "LockoutMinutes": 15
    },
    "Audit": {
      "EnableAuditLogging": true
    }
  }
}
```

---

## 🔄 Event Handling

`IAuthEventHandler` allows you to hook into the lifecycle of authentication:
*   `OnLoginSuccessAsync`: Triggered after successful token issuance.
*   `OnUserCreatedAsync`: Triggered after registration.
*   `OnAccountLockedAsync`: Triggered when lockout threshold is hit.

---

## 🎯 Best Practices

1.  **Normalization**: Always query against `NormalizedEmail` or `NormalizedUserName` (Upper Invariant).
2.  **UTC Only**: All `DateTime` properties in `Core` are expected to be UTC.
3.  **Immutability**: Treat `AuditLog` records as immutable once persisted.
