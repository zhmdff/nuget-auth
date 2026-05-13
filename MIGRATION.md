# Zhmdff.Auth — Migration Guide

This document covers all **breaking changes** and **required actions** when upgrading across versions.

---

## 🟢 v3.4.0 (Latest)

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
