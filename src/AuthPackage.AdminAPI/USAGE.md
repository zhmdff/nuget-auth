# AuthPackage.AdminAPI — Developer Reference

## 🔐 Authentication Requirements

All endpoints in the Admin API are protected by the default `Authorization` policy. You must provide a JWT in the `Authorization` header.

```http
Authorization: Bearer <Your-JWT-Token>
```

---

## 📚 Endpoints Catalog

Mapped under the `/admin/` prefix.

### 👤 User Module
*   `GET /admin/users`: List users with search (`?search=john`) and pagination (`?page=1&pageSize=20`).
*   `PATCH /admin/users/{id}/status`: Toggle `IsActive`. Body: `{ "isActive": bool }`.
*   `DELETE /admin/users/{id}`: Soft-delete user.
*   `PATCH /admin/users/{id}/roles`: Manage roles. Body: `{ "roleId": "guid", "action": "assign|remove" }`.

### 🛡 Role & Permission Module
*   `GET /admin/roles`: List all roles and their permissions.
*   `POST /admin/roles`: Create new role. Body: `{ "name": "...", "description": "..." }`.
*   `POST /admin/roles/{rid}/permissions/{pid}`: Assign permission to role.
*   `GET /admin/permissions`: List all defined permissions in the system.

### 📋 Audit Module
*   `GET /admin/audit`: Advanced query for logs.
    *   **Filters**: `userId`, `actionType`, `isSuccess`, `from`, `to`.
    *   **Response**: Paginated list of `AuditLog` records.

---

## 🎯 Permissions Quick Reference

| Resource | Action | Key Permission |
| :--- | :--- | :--- |
| Users | View | `Users.Read` |
| Users | Modify | `Users.Write` |
| Roles | View | `Roles.Read` |
| Roles | Create/Delete | `Roles.Create` |
| Roles | Assign | `Roles.Assign` |
| Audit | View | `Audit.View` |

---

## 💡 Implementation Notes

*   **SuperAdmin**: Automatically possesses all permissions. No configuration needed in the DB.
*   **Search**: The search parameter on `/admin/users` looks up `UserName`, `Email`, and `FullName` with case-insensitive normalization.
*   **Deletion**: Users are never physically removed. `DELETE` sets `IsDeleted = true`, rendering the account unusable while preserving audit history.
