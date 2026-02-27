# Zhmdff.Auth.AdminAPI — System Management

[![NuGet](https://img.shields.io/badge/nuget-Zhmdff.Auth.AdminAPI-blue)](https://www.nuget.org/packages/Zhmdff.Auth)

`AuthPackage.AdminAPI` is a modular extension that provides a powerful set of System Management endpoints. It allows you to manage users, roles, permissions, and audit trails programmatically without leaving the dashboard.

---

## 🏛 Responsibilities

*   **User Management**: Listing, paginating, searching, and managing user status (active/deactive/soft-delete).
*   **Dynamic RBAC Management**: Creating roles and permissions, and mapping them dynamically.
*   **Audit Exploration**: Querying the system's history with advanced filtering.
*   **Permission Enforcement**: Every endpoint is protected by granular permission checks.

---

## 🛡 Security Design

Each route in AdminAPI follows a strict **Permission-Based** model:
1.  **Authentication**: Requires a valid Bearer JWT.
2.  **Authorization**: Checks if the user has the required permission (e.g., `Users.Read`).
3.  **SuperAdmin Bypass**: If the user has the `SuperAdmin` role, all permission checks are automatically bypassed.
4.  **Audit Integration**: Every mutating action (Update role, delete user) is automatically logged to the `AuditLog` table.

---

## 🚀 One-Line Mapping

The Admin API is mapped using a single extension method on `IEndpointRouteBuilder`.

```csharp
var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// Mounts all /admin/* endpoints
app.MapAdminEndpoints();

app.Run();
```

---

## 📄 License
MIT License. Part of the [Zhmdff.Auth](https://github.com/zhmdff/AuthPackage) ecosystem.
