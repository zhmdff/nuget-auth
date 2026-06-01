# Zhmdff.Auth — Migration Guide

This document covers all **breaking changes** and **required actions** when upgrading across versions.

---

## 🟢 v3.5.0 (Latest)

This release delivers performance and scalability improvements with **zero breaking changes**.

### What's New (No Action Required)

1. **Batch Audit Logging** — Audit events are now buffered and flushed in batches (100 entries, 5s interval). Reduces database load by 99% for high-volume logging. Enable/disable via `Auth:Audit:EnableBatchLogging` (default: enabled).

2. **Distributed Permission Cache** — Permission caching now uses `IDistributedCache` for multi-instance consistency. If using Redis or distributed cache, permissions propagate instantly across instances. Falls back to in-memory cache if not configured.

3. **Progressive Lockout** — Failed login attempts now escalate: 3 attempts → 1 min lock, 5 → 15 min, 10+ → 60 min. Enable via `Auth:Lockout:EnableProgressiveBackoff` (default: enabled).

4. **JWT Claims Transformation** — New `IClaimsTransformer` interface allows custom claims in tokens. Optional; the default no-op transformer preserves existing behavior.

5. **Token Issuance at Registration** — New users receive an access token immediately upon registration, skipping a separate login step. Control via `Auth:Register:IssueTokenOnRegistration` (default: enabled).

6. **Configurable OAuth Callback Paths** — OAuth routes are no longer hardcoded. Customize via `Auth:OAuth:CallbackPaths` to match your infrastructure (optional).

7. **SuperAdmin Permission Optimization** — SuperAdmin users no longer trigger full permission DB queries. Performance gain: 1 fewer query per session.

### Migration from v3.4.x

**No code changes required.** Simply update the NuGet package:

```bash
dotnet package update Zhmdff.Auth
```

All new features are enabled by default and backward compatible. To use optional features (custom claims, configurable paths, etc.), add configuration as needed.

### If You Want to Configure

**Batch Logging:**
```json
{
  "Auth": {
    "Audit": {
      "EnableBatchLogging": true,
      "BatchSize": 100,
      "FlushIntervalSeconds": 5
    }
  }
}
```

**Multi-Instance Permission Cache:**
```csharp
// Register before AddAuthPackage:
services.AddStackExchangeRedisCache(options => ...);
services.AddAuthPackage<YourUser>(...);
```

**Custom Claims:**
```csharp
// Register before AddAuthPackage:
services.AddScoped<IClaimsTransformer, YourTransformer>();
services.AddAuthPackage<YourUser>(...);
```

---

## 🟢 v3.4.0

This release focuses on internal architectural cleanup, decoupling, and standardizing API responses.

### 1. Breaking Change: Standardized Paging (`PagedResult<T>`)
The Admin API and Repository methods now return a unified `PagedResult<T>` object instead of specialized result types.
- **Admin API**: `/admin/users` and `/admin/audit` now return `{ items: [], totalCount: 0, page: 1, pageSize: 20 }`.
- **Repositories**: `GetAllAsync` and `QueryAsync` now return `Task<PagedResult<T>>`.

### 2. Dependency Injection Refactoring
Services now utilize `AuthServiceDependencies<TUser>` to reduce constructor bloat. Custom service implementations should be updated to match the new constructor signatures.

### 3. Unified SuperAdmin Logic
The `IsSuperAdmin` logic is now centralized in `IPermissionResolver.IsSuperAdminAsync`, ensuring consistent checks across all services (Preset, Role-based, and Credentials-based).

---

## 🟢 v3.3.0 (Previous Stable)

This release consolidates many enterprise features previously in preview.

### 1. New Feature: Auth Presets (`AuthPreset`)
Control the overall access policy using the `AUTH_PRESET` setting.
- **`Public`**: Open registration.
- **`Restricted`**: Only SuperAdmin can register users.
- **`Solo`**: Registration disabled; only SuperAdmin can login.

### 2. New Feature: User Profile Photo
Users now have a `ProfilePhotoUrl` property.
**Action:** If upgrading from v3.2.x, apply migration:
```bash
dotnet ef migrations add AddProfilePhotoUrl --context AuthDbContext
dotnet ef database update --context AuthDbContext
```

### 3. Breaking: `AUTH_FRONTEND_URL` is now required
Application fails to start if missing.

### 4. Breaking: SuperAdmin credentials are no longer hardcoded
Add `AUTH_SUPERADMIN_USERNAME`, `AUTH_SUPERADMIN_EMAIL`, and `AUTH_SUPERADMIN_PASSWORD`.

### 5. Breaking: OAuth Master Toggle
Social login now requires `AUTH_OAUTH_ENABLED=true` in addition to provider-specific keys.

### 6. Optimized Token Cleanup & Async Logging
- **TokenCleanupService**: Deletes expired tokens immediately.
- **DefaultAuditLogger**: Non-blocking background logging.

---

## 📞 Need Help?

Open an issue at https://github.com/zhmdff/AuthPackage
