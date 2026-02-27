# Zhmdff.Auth.EmergencyAccess — Break-Glass Protocol

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.EmergencyAccess-blue)](https://www.nuget.org/packages/Zhmdff.Auth)

`AuthPackage.EmergencyAccess` provides a production-grade "Break-Glass" mechanism. It allows authorized engineers to regain control of a system during severe incidents (e.g., database corruption, admin lockout, or infrastructure failures) via a stateless, secure header-based protocol.

---

## 🏛 Responsibilities

*   **Stateless Recovery**: Bypassing the database-backed user authentication to issue an elevated JWT.
*   **Time-Limited Access**: Issuing tokens with extremely short lifespans (default 5 minutes).
*   **Forced Auditing**: Every attempt—successful or failed—is force-written to the audit trail.
*   **Infrastructure Bypass**: Enabling access even when the `Users` table is inaccessible or compromised.

---

## 🛡 Security Architecture

The Emergency Access module is built to be "Inert by Default":
1.  **Strict Opt-in**: Middleware does nothing unless `AUTH_EMERGENCY_ACCESS_ENABLED` is `true`.
2.  **Secret Header**: Validation occurs via the `X-Auth-Emergency` header against a high-entropy environment secret.
3.  **Critical Logging**: Successful logins are logged at the `Critical` level to trigger external alerting systems.
4.  **No Refresh**: Emergency tokens are one-time use; they cannot be refreshed, ensuring a minimal vulnerability window.

---

## 🚀 Activation Flow

1.  Enable via Environment Variable.
2.  Register the middleware **before** standard Authentication in the pipeline.

```mermaid
sequenceDiagram
    Client->>Middleware: [X-Auth-Emergency: Key]
    Middleware->>Middleware: Validate Key
    alt Valid
        Middleware->>Client: 200 OK + 5min SuperAdmin JWT
    else Invalid
        Middleware->>Client: 401 Unauthorized
    end
```

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
