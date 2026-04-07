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

Or in `appsettings.json`:
```json
{ "Auth": { "FrontendUrl": "https://myapp.com" } }
```

**Why:** The package needs this for OAuth post-login redirects, email links, and CORS defaults. Without it, these features break silently.

---

### 2. SuperAdmin credentials are no longer hardcoded

**Before:** Default values shipped in the package:
```
Username: zhmdff
Email: zhmdff@gmail.com
Phone: +994514771559
Password: zHmdff09!
```

**After:** Defaults are `null`. When `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true` (default), the application **fails to start** if `AUTH_SUPERADMIN_USERNAME`, `AUTH_SUPERADMIN_EMAIL`, or `AUTH_SUPERADMIN_PASSWORD` are not set.

**Action:** Add these to your configuration:
```
AUTH_SUPERADMIN_USERNAME=your-admin-username
AUTH_SUPERADMIN_EMAIL=admin@yourdomain.com
AUTH_SUPERADMIN_PASSWORD=your-strong-password
```

Or set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false` if you manage SuperAdmin users manually.

**Why:** Shipping hardcoded credentials (including a real phone number) is a security risk. Consumers should always define their own.

---

### 3. CORS is no longer registered by the package

**Before:** The package registered its own `"ZhmdffAuthCors"` policy using `AUTH_CORS_ALLOWED_ORIGINS`.
**After:** The package does **NOT** register a CORS policy. It uses **your** policy instead.

**Action — Recommended (you own CORS):**
```csharp
// Your Program.cs
builder.Services.AddCors(options =>
{
    options.AddPolicy("MyApp", p => p
        .WithOrigins("https://myapp.com")
        .AllowCredentials()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

builder.Services.AddAuthPackage<MyUser>(builder.Configuration, opt =>
{
    opt.CorsPolicyName = "MyApp"; // package uses your policy
});
```

**Action — Quick fallback (package creates inline CORS):**
If you don't want to register a named policy, the package falls back to an inline policy using your `FrontendUrl`:
```
AUTH_FRONTEND_URL=https://myapp.com
```
No further action needed — the package auto-allows `FrontendUrl` as a fallback.

**Why:** Having the package register its own CORS policy caused conflicts when consumers already had CORS configured. Now you own the policy, the package just uses it.

---

### 4. Rate limiting is disabled by default

**Before:** `AUTH_RATELIMIT_ENABLED=true` (default).
**After:** `AUTH_RATELIMIT_ENABLED=false` (default).

**Action:** If you want the package's built-in rate limiter on `/auth` endpoints, explicitly enable it:
```
AUTH_RATELIMIT_ENABLED=true
```

**Why:** Many apps already have global rate limiting (API gateway, WAF, AspNetCoreRateLimit). The package's rate limiter was conflicting with those. Now you opt in only if you need it.

---

### 5. Hierarchical configuration keys are now supported

**Before:** Only flat keys worked: `AUTH_JWT_SECRET`, `AUTH_DB_PROVIDER`, etc.
**After:** Three styles work (priority order):
1. Hierarchical: `Auth:Jwt:SecretKey`
2. Flat: `AUTH_JWT_SECRET`
3. Env var: `AUTH_JWT_SECRET`

**Action:** No action required — your existing flat keys still work. If you want to migrate to hierarchical:

```json
{
  "Auth": {
    "Jwt": { "SecretKey": "...", "Issuer": "...", "Audience": "..." },
    "Database": { "Provider": "mssql", "ConnectionString": "..." },
    "FrontendUrl": "https://myapp.com",
    "BackendUrl": "https://api.myapp.com"
  }
}
```

---

## 🟡 Non-Breaking Changes (Good to Know)

### 6. Google OAuth now uses `BackendUrl` for callback construction

**Before:** Google OAuth callback defaulted to `{FrontendUrl}/auth/google/callback`.
**After:** Google OAuth callback defaults to `{BackendUrl}/auth/google/callback`.

The OAuth flow is now: `User → Google → Backend /auth/google/callback → Backend redirects to FrontendUrl`.

**Action:** If you use Google OAuth, set:
```
AUTH_BACKEND_URL=https://api.myapp.com
```
Or set `AUTH_GOOGLE_REDIRECT_URI` explicitly.

---

### 7. `AUTH_BACKEND_URL` is a new config key

This is the base URL of your backend API. Used for OAuth callback URL construction.

```
AUTH_BACKEND_URL=https://api.myapp.com
```

**Required** when Google OAuth is enabled AND `AUTH_GOOGLE_REDIRECT_URI` is not set.

---

### 8. Package version bumped to 3.3.0

The version jump from 3.2.4 → 3.3.0 signals that this release contains breaking changes (semver minor, but significant enough to warrant the .3.0 designation).

---

### 9. Hardcoded SuperAdmin phone number and email removed

The default SuperAdmin phone (`+994514771559`) and email (`zhmdff@gmail.com`) are no longer in the compiled code. You must define your own.

---

## ✅ Pre-Upgrade Checklist

- [ ] Set `AUTH_FRONTEND_URL` to your frontend's base URL
- [ ] Set `AUTH_BACKEND_URL` to your backend's base URL (or `AUTH_GOOGLE_REDIRECT_URI` if using Google OAuth)
- [ ] Set `AUTH_SUPERADMIN_USERNAME`, `AUTH_SUPERADMIN_EMAIL`, `AUTH_SUPERADMIN_PASSWORD` — OR set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false`
- [ ] Configure CORS in your `Program.cs` and set `opt.CorsPolicyName = "YourPolicyName"` — OR rely on the `FrontendUrl` fallback
- [ ] Decide if you need rate limiting on `/auth` endpoints — if yes, set `AUTH_RATELIMIT_ENABLED=true`
- [ ] (Optional) Migrate flat keys to hierarchical format in `appsettings.json`

---

## 🆘 Common Issues After Upgrade

### "AUTH_FRONTEND_URL is required but not set"
Add `AUTH_FRONTEND_URL=https://your-frontend-url.com` to your environment or `appsettings.json`.

### "AUTH_SUPERADMIN_USERNAME is required when AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true"
Either set the three SuperAdmin config values, or set `AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=false`.

### "AUTH_GOOGLE_ENABLED=true but neither AUTH_GOOGLE_REDIRECT_URI nor AUTH_BACKEND_URL is set"
Set `AUTH_BACKEND_URL=https://api.yourdomain.com` or explicitly set `AUTH_GOOGLE_REDIRECT_URI`.

### CORS not working after upgrade
Make sure your CORS policy includes `.AllowCredentials()`. Then set `opt.CorsPolicyName = "YourPolicy"` when registering the package.

---

## 📞 Need Help?

Open an issue at https://github.com/zhmdff/AuthPackage
