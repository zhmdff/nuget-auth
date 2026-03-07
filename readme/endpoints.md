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
  "role": "SingleRole",
  "roles": ["RoleA", "RoleB"],
  "adminLevel": 0
}
```
> [!NOTE]
> `role` is the primary role (first in array). `roles` contains all assigned roles. Both are governed by the `AUTH_ROLE_ALLOW_MULTIPLE` toggle.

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
Revokes the current refresh token family and clears cookies.
- **Auth Required**: No (but typically called by authenticated users).

### `POST /auth/change-password`
Updates the current user's password.
- **Auth Required**: **Yes**
- **Payload**: `{ "currentPassword": "...", "newPassword": "..." }`

### `POST /auth/forgot-password`
Initiates the password reset flow by sending a 6-digit OTP to the user's email.
- **Payload**: `{ "identifier": "user@example.com" }`
- **Response**: `{ "success": true }` (always, to prevent user enumeration).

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
- **Response**: `{ "success": true }` on success, or error message on failure.
- **Note**: Successfully resetting a password revokes all active refresh tokens for that user.

### `GET /auth/google`
Initiates Google OAuth flow.
- **Query Params**: `?returnUrl=...` (Optional)

### `GET /auth/google-callback`
Internal callback for Google OAuth. Completes registration/login.

---

## 🛡 Admin Endpoints (`/admin`)
*Requires Authentication. SuperAdmin bypasses all permission checks.*

### Users Management
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/users` | `Users.Read` | List users with pagination and search. |
| `PATCH` | `/admin/users/{id}/status` | `Users.Write` | Toggle user active/inactive status. |
| `DELETE` | `/admin/users/{id}` | `Users.Write` | Soft-delete a user. |
| `PATCH` | `/admin/users/{id}/roles` | `Roles.Assign` | Assign/Remove roles (`{ "roleId": "...", "action": "Assign/Remove" }`). |

### Roles & Permissions
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/roles` | `Roles.Read` | List all available roles. |
| `POST` | `/admin/roles` | `Roles.Create` | Create a new role. |
| `POST` | `/admin/roles/{roleId}/permissions/{permId}` | `Roles.Create` | Link permission to role. |
| `DELETE` | `/admin/roles/{roleId}/permissions/{permId}` | `SuperAdmin` | Unlink permission from role. |
| `GET` | `/admin/permissions` | `Permissions.Read` | List all available permissions. |
| `POST` | `/admin/permissions` | `Permissions.Create` | Create a new permission. |

### Audit Logs
| Method | Route | Permission | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/admin/audit` | `Audit.View` | Query audit logs with extensive filters. |
