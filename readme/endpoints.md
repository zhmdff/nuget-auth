# Zhmdff.Auth API Endpoints

This document provides a detailed reference for all endpoints exposed by the **Zhmdff.Auth** package.

---

## 🔐 Auth Endpoints (`/auth`)
*Anonymous access (unless specified), rate-limited by default.*

### `POST /auth/register`
Creates a new user account.
- **Payload**:
  ```json
  {
    "identifier": "user@example.com",
    "password": "StrongPassword123!",
    "fullName": "John Doe"
  }
  ```
- **Response**: `AuthResult` containing `UserDto` on success.

### Shared Response Structure: `UserDto`
Present in `AuthResult.user` and list responses.
```json
{
  "id": "guid",
  "email": "user@example.com",
  "username": "johndoe",
  "fullName": "John Doe",
  "isActive": true,
  "roles": ["RoleA", "RoleB"]
}
```

### `POST /auth/login`
Primary authentication endpoint.
- **Payload**:
  ```json
  {
    "identifier": "user@example.com",
    "password": "StrongPassword123!"
  }
  ```
- **Response**: `AuthResult` containing `AccessToken` and `UserDto`. Sets `auth_refresh` HttpOnly cookie.

### `POST /auth/refresh`
Refreshes the access token using a refresh token.
- **Payload**: Optional `{ "refreshToken": "..." }`. Automatically pulls from `auth_refresh` cookie if enabled.
- **Response**: `AuthResult` with new `AccessToken`.

### `POST /auth/logout`
Revokes the current refresh token and its entire family, and clears cookies.
- **Auth Required**: No (but typically called by authenticated users).

### `POST /auth/change-password`
Updates the current user's password.
- **Auth Required**: **Yes**
- **Payload**: `{ "currentPassword": "...", "newPassword": "..." }`

### `POST /auth/forgot-password`
Initiates the password reset flow.
- **Payload**: `{ "identifier": "user@example.com" }`

### `POST /auth/reset-password`
Completes the password reset using the emailed OTP.
- **Payload**:
  ```json
  {
    "identifier": "user@example.com",
    "otp": "123456",
    "newPassword": "NewStrongPassword123!"
  }
  ```

### `POST /auth/mfa/setup`
Initiates TOTP 2FA setup for the authenticated user.
- **Auth Required**: **Yes**
- **Response**: `TwoFactorSetupResult` containing `sharedKey` and `qrCodeUri`.

### `POST /auth/mfa/verify`
Verifies a TOTP code and completes login if 2FA was required.
- **Payload**:
  ```json
  {
    "userId": "guid",
    "code": "123456"
  }
  ```
- **Response**: `AuthResult` with tokens on success.

### `GET /auth/google`
Initiates Google OAuth flow.
- **Query Params**: `?returnUrl=...` (Optional)

### `GET /auth/google-callback`
Internal callback for Google OAuth.

---

## 🛡 Admin Endpoints (`/admin`)
*Requires Authentication.*

### Users Management
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/users` | `Users.Read` | List users. Params: `page`, `pageSize`, `search`. |
| `POST` | `/admin/users/{id}/status` | `Users.Write` | Set status: `{ "isActive": true/false }`. |
| `DELETE` | `/admin/users/{id}` | `Users.Write` | Soft-delete a user. |
| `PATCH` | `/admin/users/{id}/roles` | `Roles.Assign` | Assign/Remove roles: `{ "roleId": "...", "action": "Assign/Remove" }`. |

### Roles & Permissions
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/roles` | `Roles.Read` | List all available roles. |
| `POST` | `/admin/roles` | `Roles.Create` | Create role: `{ "name": "...", "description": "..." }`. |
| `POST` | `/admin/roles/{roleId}/permissions/{permId}` | `Roles.Create` | Link permission to role. |
| `DELETE` | `/admin/roles/{roleId}/permissions/{permId}` | `SuperAdmin` | Unlink permission from role. |
| `GET` | `/admin/permissions` | `Permissions.Read` | List all available permissions. |
| `POST` | `/admin/permissions` | `Permissions.Create` | Create permission: `{ "name": "...", "description": "..." }`. |

### Audit Logs
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/audit` | `Audit.View` | Query logs. Body/Params: `AuditLogQuery`. |
