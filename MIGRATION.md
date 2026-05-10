# Zhmdff.Auth v3.5.0 — Migration Guide

This document covers all **breaking changes** and **required actions** when upgrading to v3.5.0.

---

## 🟢 New Features

### 1. Auth Presets (`AuthPreset`)
You can now control the overall access policy of your backend using the `AUTH_PRESET` setting.

| Preset | Behavior |
| :--- | :--- |
| **`Public`** (Default) | Open for all. Anyone can register and login. |
| **`Restricted`** | Only **SuperAdmin** can register users. Public registration is blocked. |
| **`Solo`** | Registration disabled. **Strictly only the SuperAdmin** can log in. All other accounts are ignored. |

**Action:** Set `AUTH_PRESET=Solo` or `Auth:Preset:Solo` if you want a private instance.

---

## 🔴 Breaking Changes (Must Fix)

### 2. OAuth Master Toggle
Social login now requires a master toggle to be enabled. Even if a provider (like Google) is configured, it will be **ignored** unless the master switch is `true`.

**Action:** If you use social login, add this to your config:
```
AUTH_OAUTH_ENABLED=true
```

---

# Zhmdff.Auth v3.4.0 — Migration Guide

---

## 🟢 New Features

### 3. GitHub, Facebook, and Apple OAuth support
Three new social providers are now available. 

**Action:** Enable `AUTH_OAUTH_ENABLED=true` and then configure your providers:

**GitHub:** `AUTH_GITHUB_ENABLED=true`, `AUTH_GITHUB_CLIENT_ID`, `AUTH_GITHUB_CLIENT_SECRET`
**Facebook:** `AUTH_FACEBOOK_ENABLED=true`, `AUTH_FACEBOOK_CLIENT_ID`, `AUTH_FACEBOOK_CLIENT_SECRET`
**Apple:** `AUTH_APPLE_ENABLED=true`, `AUTH_APPLE_CLIENT_ID`, `AUTH_APPLE_TEAM_ID`, `AUTH_APPLE_KEY_ID`, `AUTH_APPLE_PRIVATE_KEY`

### 4. User Profile Photo
Users now have a `ProfilePhotoUrl` property. It is included in the `UserDto` and the `profile_photo` claim in the JWT.

---

## 🔴 Breaking Changes (Must Fix)

### 5. Database Migration Required (ProfilePhotoUrl)
A new field was added to the `BaseAuthUser` entity. You **MUST** apply a migration.

**Action:**
```bash
dotnet ef migrations add AddProfilePhotoUrl --context AppDbContext
dotnet ef database update --context AppDbContext
```

---

## 🟡 Internal Improvements

### 6. Optimized Token Cleanup & Async Logging
- **TokenCleanupService**: Now deletes expired tokens immediately.
- **DefaultAuditLogger**: Now uses background scopes to save logs (non-blocking).

---

# Zhmdff.Auth v3.3.0 — Migration Guide

This document covers all **breaking changes** and **required actions** when upgrading from v3.2.x to v3.3.0.

---

## 🔴 Breaking Changes (Must Fix)

### 1. `AUTH_FRONTEND_URL` is now required

**Before:** Optional, silently ignored if not set.
**After:** Application **fails to start** if missing.

```
AUTH_FRONTEND_URL=https://myapp.com
```

---

### 2. SuperAdmin credentials are no longer hardcoded

**Before:** Default values shipped in the package (zhmdff/zhmdff@gmail.com).
**After:** Defaults are `null`. Application **fails to start** if credentials are missing while `CreateIfNotExists` is true.

**Action:** Add `AUTH_SUPERADMIN_USERNAME`, `AUTH_SUPERADMIN_EMAIL`, and `AUTH_SUPERADMIN_PASSWORD`.

---

### 3. CORS is no longer registered by the package

**Action:** Configure CORS in your `Program.cs` and set `opt.CorsPolicyName = "YourPolicy"` in `AddAuthPackage`.

---

## 📞 Need Help?

Open an issue at https://github.com/zhmdff/AuthPackage
