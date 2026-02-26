# AuthPackage.AdminAPI — Developer Reference

## Overview

`AuthPackage.AdminAPI` exposes a set of minimal API endpoints under the `/admin` prefix. All endpoints:

- Require JWT authentication (`RequireAuthorization()`)
- Enforce permission checks via `IPermissionResolver`
- Allow `SuperAdmin` to bypass all permission checks automatically
- Write audit trail entries for every mutating operation

---

## Registration

```csharp
// Program.cs
app.MapAdminEndpoints(); // from AuthPackage.AdminAPI
```

No additional DI registration is needed — all services (`IAdminService`, `IPermissionResolver`) are registered by `AddAuthPackage<TUser>()`.

---

## Authentication

Every request must include a valid JWT in the `Authorization` header:

```http
Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...
```

The token must contain:
- `NameIdentifier` claim (the user's `Guid` ID)
- At least one `role` claim (or `permission` claims for non-SuperAdmin access)

---

## Permission Model

For each endpoint, the permission check follows this logic:

```
1. Extract userId from token (NameIdentifier claim)
2. Extract roles from token (role claims)
3. If IPermissionResolver.IsSuperAdmin(roles) → allow immediately
4. Otherwise → call IPermissionResolver.HasPermissionAsync(userId, "<permission>")
5. If neither → return 403 Forbidden
```

**SuperAdmin always passes — no permission needs to be assigned to the SuperAdmin role.**

---

## Endpoints Reference

### Users

---

#### `GET /admin/users`

List all non-deleted users with their assigned roles.

**Permission:** `Users.Read`

**Query parameters:**

| Parameter | Type | Default | Description |
|---|---|---|---|
| `page` | int | 1 | Page number (1-based) |
| `pageSize` | int | 20 | Items per page |
| `search` | string | null | Searches NormalizedEmail, NormalizedUserName, FullName |

**Response:**

```json
{
  "users": [
    {
      "id": "uuid",
      "userName": "john",
      "email": "john@example.com",
      "phoneNumber": "+994501234567",
      "fullName": "John Doe",
      "isActive": true,
      "isDeleted": false,
      "createdAt": "2026-01-01T00:00:00Z",
      "lastLoginAt": "2026-02-20T12:00:00Z",
      "emailConfirmed": true,
      "phoneNumberConfirmed": false,
      "twoFactorEnabled": false,
      "roles": ["Editor", "Viewer"]
    }
  ],
  "total": 142,
  "page": 1,
  "pageSize": 20
}
```

---

#### `PATCH /admin/users/{id}/status`

Activate or deactivate a user account. Does not delete the user.

**Permission:** `Users.Write`

**Body:**

```json
{ "isActive": false }
```

**Behavior:**
- Sets `IsActive` on the user record
- Logs `UserActivated` or `UserDeactivated` in audit log
- Active sessions are not invalidated immediately (JWT expiry applies)
- Subsequent login attempts will be rejected if `IsActive=false`

**Response:** `200 OK` or `404 Not Found`

---

#### `DELETE /admin/users/{id}`

Soft-delete a user. Sets `IsDeleted=true` and `IsActive=false`. The user record remains in the database.

**Permission:** `Users.Write`

**Behavior:**
- User cannot log in after soft delete
- User does not appear in `GET /admin/users` results
- Refresh tokens remain in DB but will fail authentication (IsDeleted check)
- Logs `UserSoftDeleted` in audit log
- This operation is one-way through the API — recovery requires direct DB access

**Response:** `200 OK` or `404 Not Found`

---

#### `PATCH /admin/users/{id}/roles`

Assign or remove a role from a user.

**Permission:** `Roles.Assign`

**Body:**

```json
{ "roleId": "uuid", "action": "assign" }
```

OR:

```json
{ "roleId": "uuid", "action": "remove" }
```

**Behavior:**
- `action: "assign"` — idempotent, silently skips if already assigned
- `action: "remove"` — silently skips if not assigned
- Logs `RoleAssigned` or `RoleRemoved` in audit log
- Raises `IAuthEventHandler.OnRoleAssignedAsync` on assignment

**Response:** `200 OK` or `400 Bad Request`

---

### Roles

---

#### `GET /admin/roles`

List all roles including their assigned permissions.

**Permission:** `Roles.Read`

**Response:**

```json
[
  {
    "id": "uuid",
    "name": "Editor",
    "normalizedName": "EDITOR",
    "description": "Can create and edit content",
    "isSystem": false,
    "createdAt": "2026-01-01T00:00:00Z",
    "rolePermissions": [
      {
        "permissionId": "uuid",
        "permission": {
          "id": "uuid",
          "name": "Users.Read",
          "resource": "Users",
          "action": "Read"
        }
      }
    ]
  }
]
```

---

#### `POST /admin/roles`

Create a new role.

**Permission:** `Roles.Create`

**Body:**

```json
{ "name": "ContentManager", "description": "Manages blog content" }
```

**Rules:**
- `name` is normalized automatically (`NormalizedName = name.Trim().ToUpperInvariant()`)
- Duplicate role names will produce a DB unique constraint violation (409-level error from EF)
- `IsSystem` is always `false` for roles created via API
- Logs `RoleCreated` in audit log

**Response:** `201 Created` with the new role object.

---

#### `POST /admin/roles/{roleId}/permissions/{permissionId}`

Assign a permission to a role. Idempotent.

**Permission:** `Roles.Create`

**Response:** `200 OK`

**Behavior:**
- Silently no-ops if the permission is already assigned
- Logs `PermissionAssignedToRole` in audit log

---

#### `DELETE /admin/roles/{roleId}/permissions/{permissionId}`

Remove a permission from a role.

**Permission:** SuperAdmin only

**Response:** `200 OK`

**Behavior:**
- Logs `PermissionRemovedFromRole` in audit log

> Removing permissions from roles is restricted to SuperAdmin to prevent privilege escalation by an admin removing their own oversight permissions.

---

### Permissions

---

#### `GET /admin/permissions`

List all registered permissions.

**Permission:** `Permissions.Read`

**Response:**

```json
[
  {
    "id": "uuid",
    "name": "Users.Read",
    "normalizedName": "USERS.READ",
    "description": "View user list and details",
    "resource": "Users",
    "action": "Read",
    "createdAt": "2026-01-01T00:00:00Z"
  }
]
```

Results sorted by `Resource ASC, Action ASC`.

---

#### `POST /admin/permissions`

Create a new permission.

**Permission:** `Permissions.Create`

**Body:**

```json
{ "name": "Reports.Export", "description": "Export reports to CSV/Excel" }
```

**Rules:**
- `name` must follow `Resource.Action` convention (enforced by convention, not validated by code)
- `resource` and `action` are split automatically by the first `.` character
- `NormalizedName` is uppercased automatically
- Duplicate names produce a DB unique constraint violation
- Logs `PermissionCreated` in audit log

**Response:** `201 Created` with the new permission object.

---

### Audit

---

#### `GET /admin/audit`

Query the audit log with full filter support.

**Permission:** `Audit.View`

**Query parameters:**

| Parameter | Type | Description |
|---|---|---|
| `userId` | `Guid?` | Filter by the user who performed the action |
| `actionType` | `string?` | Exact match on ActionType (e.g. `Login`) |
| `isSuccess` | `bool?` | Filter by success/failure |
| `from` | `DateTime?` | Start of time range (inclusive) |
| `to` | `DateTime?` | End of time range (inclusive) |
| `page` | `int` | Default: 1 |
| `pageSize` | `int` | Default: 50 |

**Example query:**

```http
GET /admin/audit?actionType=Login&isSuccess=false&from=2026-02-01&page=1&pageSize=100
Authorization: Bearer {token}
```

**Response:**

```json
{
  "logs": [
    {
      "id": "uuid",
      "userId": "uuid",
      "actionType": "Login",
      "entityName": "User",
      "entityId": "uuid",
      "ipAddress": "203.0.113.1",
      "userAgent": "Mozilla/5.0...",
      "isSuccess": false,
      "failureReason": "Invalid password",
      "timestamp": "2026-02-15T14:22:10Z"
    }
  ],
  "total": 38,
  "page": 1,
  "pageSize": 100
}
```

---

## Error Responses

All endpoints return structured errors:

| HTTP Status | Meaning |
|---|---|
| `401 Unauthorized` | Missing or invalid JWT |
| `403 Forbidden` | Valid JWT but insufficient permission |
| `404 Not Found` | Entity not found |
| `400 Bad Request` | Invalid request body or business rule violation |

---

## Permission Quick Reference

| Endpoint | Permission Required |
|---|---|
| `GET /admin/users` | `Users.Read` |
| `PATCH /admin/users/{id}/status` | `Users.Write` |
| `DELETE /admin/users/{id}` | `Users.Write` |
| `PATCH /admin/users/{id}/roles` | `Roles.Assign` |
| `GET /admin/roles` | `Roles.Read` |
| `POST /admin/roles` | `Roles.Create` |
| `POST /admin/roles/{rid}/permissions/{pid}` | `Roles.Create` |
| `DELETE /admin/roles/{rid}/permissions/{pid}` | SuperAdmin only |
| `GET /admin/permissions` | `Permissions.Read` |
| `POST /admin/permissions` | `Permissions.Create` |
| `GET /admin/audit` | `Audit.View` |

---

## Recommended Minimum Permission Sets

### Viewer

```
Users.Read
Roles.Read
Permissions.Read
Audit.View
```

### Editor / HR Admin

```
Users.Read
Users.Write
Roles.Read
Roles.Assign
```

### System Administrator

```
Users.Read
Users.Write
Roles.Read
Roles.Create
Roles.Assign
Permissions.Read
Permissions.Create
Audit.View
```

### SuperAdmin

Bypasses all checks — no permissions need to be assigned.
