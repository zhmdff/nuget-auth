# AuthPackage.EmergencyAccess — Implementation Reference

## 🛠 Configuration

| Variable | Description |
| :--- | :--- |
| `AUTH_EMERGENCY_ACCESS_ENABLED` | Set to `true` to activate the middleware. |
| `AUTH_EMERGENCY_ACCESS_KEY` | A long, complex secret key. |
| `AUTH_EMERGENCY_ACCESS_EXPIRE_MIN`| *(Default: 5)* Token TTL in minutes. |

---

## 🚦 Middleware Pipeline Registration

> [!IMPORTANT]
> The Emergency Access middleware must be registered **before** `app.UseAuthentication()`.

```csharp
var app = builder.Build();

// Intercepts the emergency header BEFORE standard JWT validation
app.UseEmergencyAccess<ApplicationUser>();

app.UseAuthentication();
app.UseAuthorization();
```

---

## 📖 Usage Protocol

To trigger the emergency flow, send any request to any endpoint with the following header:

```http
GET /api/v1/health
X-Auth-Emergency: My-Super-Secure-Emergency-Key
```

**Success (200 OK)**:
The middleware will intercept the request and return a JSON body containing a `accessToken`. No other logic will be executed for this request.

**Failure (401 Unauthorized)**:
If the key matches but the feature is disabled, or the key is incorrect, a 401 response is returned.

---

## 🕵️ Audit Log Specification

Every invocation creates an `AuditLog` entry with `ActionType: EmergencyAccessUsed`.

*   **UserId**: `Guid.Empty` (indicates system-level access).
*   **IP**: The caller's Remote IP Address is captured.
*   **UserAgent**: The caller's UserAgent is captured.
*   **IsSuccess**: `true` if a token was granted.

---

## 🎯 Post-Incident Procedures

After using the emergency key:
1.  **Revoke**: Rotate the `AUTH_EMERGENCY_ACCESS_KEY` immediately.
2.  **Disable**: Set `AUTH_EMERGENCY_ACCESS_ENABLED=false` until next required.
3.  **Review**: Check the `AuditLog` table for all actions performed by `Guid.Empty` within that time window.
