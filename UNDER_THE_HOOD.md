# 🔍 Under the Hood — What Happens When You Use Zhmdff.Auth

This document explains **exactly** what happens behind the scenes when you install and use this package. No magic — just a clear lifecycle of every step.

---

## 🏗️ Step 1: Configuration Setup

The package supports **three configuration styles** simultaneously: hierarchical JSON, flat JSON, and environment variables.

### Access Presets
The `AUTH_PRESET` setting determines the global entry policy. 
- **Public**: Standard open registration.
- **Restricted**: Service-layer check ensures only a caller with the `SuperAdmin` role can invoke `RegisterAsync`.
- **Solo**: The ultimate private mode. `RegisterAsync` is hard-blocked, and `LoginAsync` verifies if the user matches the configured SuperAdmin credentials.

---

## ⚙️ Step 2: `AddAuthPackage<TUser>()` — Service Registration

### 2.8 — Social OAuth
Social providers are registered **only if** `AUTH_OAUTH_ENABLED` is true. 
1. The package checks the master toggle.
2. If true, it checks each individual provider toggle (`AUTH_GOOGLE_ENABLED`, etc.).
3. Only providers that pass both checks are added to the DI container.

### 2.1 — Configuration Injection
In v3.4.0, sub-options are registered as direct Singletons. When you inject `JwtOptions` or `EmergencyAccessOptions`, you are receiving the pre-computed, validated configuration object directly, ensuring zero-latency configuration access and robust DI validation.

### 2.12 — Hosted Services
| Service | Purpose |
|---------|---------|
| `TokenCleanupService<TUser>` | Immediately deletes expired tokens; deletes revoked tokens after 30 days. |
| `SuperAdminSeeder<TUser>` | Creates the initial SuperAdmin. **Mandatory in Solo/Restricted presets.** |

---

## 🔄 Step 3: `UseAuthPackage<TUser>()` — Middleware Pipeline

### 3.1 — Startup Validation
`EnvStartupValidator` ensures that if you choose a `Solo` or `Restricted` preset, you have also provided `AUTH_SUPERADMIN_USERNAME`, `AUTH_SUPERADMIN_EMAIL`, and `AUTH_SUPERADMIN_PASSWORD`. It also validates OAuth credentials only for providers that are enabled.

---

## 🌐 Step 5: `MapAuthEndpoints<TUser>()` — Route Registration

### Modular Social Mapping
The package uses a generic `MapSocialAuthEndpoints` method. It iterates through the supported providers (Google, GitHub, Facebook, Apple) and maps their routes **only if** the master toggle and the specific provider toggle are enabled. This prevents "Dead Endpoints" from appearing in your OpenAPI/Swagger documentation.

---

## 🛡️ Service Layer Gatekeeping

### Solo Mode Login
In `Solo` mode, the `AuthService` performs a secondary check after password verification:
```csharp
if (_options.Preset == AuthPreset.Solo && !IsSuperAdmin(user)) {
    return Result.Failure("Invalid credentials"); // Even if password is correct!
}
```
This ensures that even if other users exist in the database (from a previous `Public` mode), they cannot log in when the instance is switched to `Solo`.

---

## 📞 Need Help?

Open an issue at https://github.com/zhmdff/AuthPackage
