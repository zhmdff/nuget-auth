# Zhmdff.Auth.Web — Implementation Reference

## 🛠 Basic Registration

```csharp
var builder = WebApplication.CreateBuilder(args);

// Registers Core, Infrastructure, and Security components
builder.Services.AddAuthPackage<ZhmdffAuthUser>(builder.Configuration);

var app = builder.Build();

// Wires up Middleware and Routes
app.UseAuthPackage<ZhmdffAuthUser>(); 
app.MapAuthEndpoints<ZhmdffAuthUser>();
app.MapAdminEndpoints<ZhmdffAuthUser>();

app.Run();
```

---

## 🔐 Auth Endpoints Reference

All endpoints are mapped to the `/auth` group.

### `POST /auth/register`
Creates a new `TUser`.
*   **Payload**: `{ identifier, password, fullName }`
*   **Identifier**: Auto-detects if input is Email, Phone, or Username.

### `POST /auth/login`
Generates the core session.
*   **Payload**: `{ identifier, password }`
*   **Response**: Returns `accessToken`, `refreshToken`, user metadata, and specific permissions.

### `POST /auth/refresh`
Swaps the Refresh Token.
*   **Mechanism**: Reads from `auth_refresh` cookie (if enabled) or request body.

### `POST /auth/mfa/setup`
Initiates TOTP 2FA setup. Requires an authenticated session. Returns a shared secret and QR code URI.

### `POST /auth/mfa/verify`
Finalizes 2FA setup OR completes login if 2FA was required.

---

## 🌐 Pluggable Social Auth

Register custom providers before `AddAuthPackage`:

```csharp
builder.Services.AddScoped<I0AuthProvider, MyCustomProvider>();
builder.Services.AddAuthPackage<ZhmdffAuthUser>(builder.Configuration);
```

The mapper will automatically expose `GET /auth/{provider_name}` and `GET /auth/{provider_name}/callback`.

---

## 🍪 Secure Cookie Policy

The Web project defaults to high-security cookie settings for Refresh Tokens:
*   `HttpOnly`: `true` (Prevents XSS theft).
*   `Secure`: `true` (HTTPS only).
*   `SameSite`: `Strict` (Prevents CSRF).
*   `IsEssential`: `true` (Important for GDPR).

Override via options:
```csharp
services.AddAuthPackage<ZhmdffAuthUser>(config, opt => {
    opt.Cookie.CookieName = "my_app_session";
    opt.Cookie.SameSite = "Lax"; // Useful for cross-domain frontends
});
```

---

## 🛡 Authorization Policies

Registered automatically and available for use with `.RequireAuthorization()`:
*   `SuperAdminOnly`: Requires the `SuperAdmin` role.
*   `AdminOrSuperAdmin`: Requires any administrative tier.
*   `Authenticated`: Standard JWT verification.

Example:
```csharp
app.MapGet("/v1/secure-data", () => "Secret").RequireAuthorization("SuperAdminOnly");
```

---

## 🚦 Rate Limiting

Sensitive routes are protected by the `AuthPolicy`.
*   **Default**: 10 requests per 60 seconds.
*   **Customization**:
```csharp
opt.RateLimit.PermitLimit = 5;
opt.RateLimit.WindowSeconds = 30;
```
> [!NOTE]
> Ensure `app.UseRateLimiter()` is called in your middleware pipeline.
