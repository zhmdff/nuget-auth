# AuthPackage.EmergencyAccess — Developer Reference

## Overview

`AuthPackage.EmergencyAccess` provides a break-glass mechanism for scenarios where normal authentication is unavailable (e.g. all admin accounts are locked, the SuperAdmin password is lost, or a critical production incident requires immediate elevated access).

It functions as ASP.NET Core middleware that intercepts the `X-Auth-Emergency` HTTP header, validates its value against an ENV-configured key, and issues an extremely short-lived (5-minute) JWT with SuperAdmin privileges.

**Every attempt — success or failure — is audited.**

---

## Threat Model and Intended Use

This feature is designed for the following scenario only:

> A senior engineer on the team needs to access the admin panel during a production incident and all administrative accounts are inaccessible.

It is **not** a substitute for:
- Proper backup admin accounts
- Secrets manager access to rotate the SuperAdmin password
- Standard credential recovery flows

---

## Setup

### 1. Enable via ENV

```env
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=a-long-random-secret-key-that-nobody-can-guess
```

If `AUTH_EMERGENCY_ACCESS_ENABLED` is `false` or not set, the middleware is fully inert — it passes all requests through without any processing.

### 2. Register the middleware in `Program.cs`

The middleware **must** be placed **before** `UseAuthentication()`:

```csharp
app.UseEmergencyAccess<ApplicationUser>(); // BEFORE UseAuthentication
app.UseAuthentication();
app.UseAuthorization();
```

If placed after `UseAuthentication()`, the endpoint will still function as a pass-through since the middleware does not delegate to `UseAuthentication` — but the order matters for pipeline clarity.

---

## Usage

Include the header on **any request** to any path:

```http
GET /
X-Auth-Emergency: a-long-random-secret-key-that-nobody-can-guess
```

The middleware intercepts the request at the header detection point and **does not forward it** to the next middleware or endpoint.

### Success Response

```json
HTTP/1.1 200 OK
Content-Type: application/json

{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresInMinutes": 5,
  "warning": "This is an emergency access token. All usage is audited."
}
```

The token:
- Carries `role: SuperAdmin` and `role: Emergency` claims
- Has a 5-minute expiry (configurable via `EmergencyAccessOptions.TokenExpiryMinutes`)
- Contains `project_id` if configured
- Has `sub` set to `Guid.Empty` (not a real user ID) — admin UI should display this clearly

### Failure Responses

**Disabled:**
```json
HTTP/1.1 401 Unauthorized
{ "error": "Emergency access is disabled" }
```

**Wrong key:**
```json
HTTP/1.1 401 Unauthorized
{ "error": "Invalid emergency key" }
```

Both failure cases are still audited.

---

## Security Rules

### What makes this safe

1. **Only active when explicitly enabled** — `Enabled=false` (default) means the header is completely ignored
2. **Key is a full secret** — treat it like an API master key; store it in a secrets manager, not in `.env` files checked into source control
3. **5-minute TTL** — the token self-destructs. Even if it is intercepted, the window is minimal
4. **Every attempt is audited** — both successes and failures are written to the `AuditLog` table as `EmergencyAccessUsed`
5. **IP is logged** — the caller's IP address appears in the audit record
6. **Critical log level** — successful issuance is logged at `LogLevel.Critical` so it appears in every alerting system
7. **No real user is involved** — the token uses `Guid.Empty` as `sub`, making it distinguishable from any real user token

### What you must do

- [ ] Store `AUTH_EMERGENCY_ACCESS_KEY` in a secrets manager (e.g. Azure Key Vault, AWS Secrets Manager, Vault)
- [ ] Rotate `AUTH_EMERGENCY_ACCESS_KEY` after every use
- [ ] Set up an alert on `ActionType=EmergencyAccessUsed` in your audit log monitoring
- [ ] Set `AUTH_EMERGENCY_ACCESS_ENABLED=false` except during incident windows
- [ ] Audit the 5-minute window after emergency access: review all `/admin/*` requests made

### What this does NOT do

- Does not bypass HTTPS — use this only over TLS
- Does not create a real user record
- Does not persist any session — the short refresh token is not created; only the 5-minute JWT is issued
- Does not bypass rate limiting on other endpoints (the middleware short-circuits before rate limiting applies to this specific path, but the JWT it returns is subject to normal auth rules on protected endpoints)

---

## Audit Log Records

Every emergency access attempt writes to the audit table:

**Successful issuance:**

```json
{
  "actionType": "EmergencyAccessUsed",
  "isSuccess": true,
  "entityName": "System",
  "ipAddress": "203.0.113.42",
  "userAgent": "curl/7.88.1",
  "timestamp": "2026-02-26T19:00:00Z"
}
```

**Failed attempt (wrong key):**

```json
{
  "actionType": "EmergencyAccessUsed",
  "isSuccess": false,
  "failureReason": "Invalid emergency key",
  "ipAddress": "203.0.113.42",
  "timestamp": "2026-02-26T19:00:01Z"
}
```

---

## Token Claims

The emergency JWT contains:

| Claim | Value |
|---|---|
| `sub` / `NameIdentifier` | `00000000-0000-0000-0000-000000000000` |
| `name` | `__emergency__` |
| `role` | `SuperAdmin` |
| `role` | `Emergency` |
| `project_id` | Your `AUTH_PROJECT_ID` value |
| `exp` | `now + 5 minutes` |
| `jti` | Random Guid (replay protection) |

The `Emergency` role allows admin UI to display a distinct badge or warning banner when emergency access is in use.

---

## Configuration Reference

```csharp
// Via options (code-based)
builder.Services.AddAuthPackage<ApplicationUser>(builder.Configuration, opt =>
{
    opt.EmergencyAccess.Enabled = true;
    opt.EmergencyAccess.Key = "my-secret-key";
    opt.EmergencyAccess.TokenExpiryMinutes = 5; // do not increase in production
});
```

Or via ENV (recommended):

```env
AUTH_EMERGENCY_ACCESS_ENABLED=true
AUTH_EMERGENCY_ACCESS_KEY=my-secret-key
```

---

## Incident Response Playbook

When using emergency access during an incident:

1. Retrieve `AUTH_EMERGENCY_ACCESS_KEY` from the secrets manager
2. Make the HTTP request from a known, traceable IP
3. Use the 5-minute token to perform the minimum necessary admin actions
4. Close the token (do not store it anywhere)
5. Immediately rotate `AUTH_EMERGENCY_ACCESS_KEY`
6. Set `AUTH_EMERGENCY_ACCESS_ENABLED=false` and redeploy
7. Review the audit log for `EmergencyAccessUsed` and all subsequent admin actions in the 5-minute window
8. File an incident report documenting the usage
