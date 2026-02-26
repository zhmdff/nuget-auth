using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;

namespace AuthPackage.AdminAPI;

public static class AdminEndpoints
{
    /// <summary>
    /// Maps /admin/* endpoints. All routes require authentication.
    /// SuperAdmin bypasses permission checks automatically via IPermissionResolver.
    /// </summary>
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/admin")
            .RequireAuthorization();

        // ---- Users ----

        group.MapGet("/users", async (
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context,
            int page = 1,
            int pageSize = 20,
            string? search = null) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Users.Read"))
                return Results.Forbid();

            var result = await adminService.GetUsersAsync(page, pageSize, search);
            return Results.Ok(result);
        });

        group.MapPatch("/users/{id:guid}/status", async (
            Guid id,
            StatusRequest body,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Users.Write"))
                return Results.Forbid();

            var ok = await adminService.SetUserStatusAsync(id, body.IsActive, userId.Value);
            return ok ? Results.Ok() : Results.NotFound();
        });

        group.MapDelete("/users/{id:guid}", async (
            Guid id,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Users.Write"))
                return Results.Forbid();

            var ok = await adminService.SoftDeleteUserAsync(id, userId.Value);
            return ok ? Results.Ok() : Results.NotFound();
        });

        group.MapPatch("/users/{id:guid}/roles", async (
            Guid id,
            UserRolesRequest body,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Roles.Assign"))
                return Results.Forbid();

            bool ok;
            if (body.Action == "assign")
                ok = await adminService.AssignRoleToUserAsync(id, body.RoleId, userId.Value);
            else
                ok = await adminService.RemoveRoleFromUserAsync(id, body.RoleId, userId.Value);

            return ok ? Results.Ok() : Results.BadRequest();
        });

        // ---- Roles ----

        group.MapGet("/roles", async (
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Roles.Read"))
                return Results.Forbid();

            var result = await adminService.GetRolesAsync();
            return Results.Ok(result);
        });

        group.MapPost("/roles", async (
            CreateRoleRequest body,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Roles.Create"))
                return Results.Forbid();

            var role = await adminService.CreateRoleAsync(body.Name, body.Description, userId.Value);
            return Results.Created($"/admin/roles/{role.Id}", role);
        });

        group.MapPost("/roles/{roleId:guid}/permissions/{permissionId:guid}", async (
            Guid roleId,
            Guid permissionId,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Roles.Create"))
                return Results.Forbid();

            await adminService.AssignPermissionToRoleAsync(roleId, permissionId, userId.Value);
            return Results.Ok();
        });

        group.MapDelete("/roles/{roleId:guid}/permissions/{permissionId:guid}", async (
            Guid roleId,
            Guid permissionId,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles))
                return Results.Forbid();

            await adminService.RemovePermissionFromRoleAsync(roleId, permissionId, userId.Value);
            return Results.Ok();
        });

        // ---- Permissions ----

        group.MapGet("/permissions", async (
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Permissions.Read"))
                return Results.Forbid();

            var result = await adminService.GetPermissionsAsync();
            return Results.Ok(result);
        });

        group.MapPost("/permissions", async (
            CreatePermissionRequest body,
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(userId.Value, "Permissions.Create"))
                return Results.Forbid();

            var perm = await adminService.CreatePermissionAsync(body.Name, body.Description, userId.Value);
            return Results.Created($"/admin/permissions/{perm.Id}", perm);
        });

        // ---- Audit ----

        group.MapGet("/audit", async (
            IAdminService adminService,
            IPermissionResolver permissionResolver,
            HttpContext context,
            Guid? userId = null,
            string? actionType = null,
            bool? isSuccess = null,
            DateTime? from = null,
            DateTime? to = null,
            int page = 1,
            int pageSize = 50) =>
        {
            var callerId = GetUserId(context);
            if (callerId == null) return Results.Unauthorized();

            var roles = context.User.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!permissionResolver.IsSuperAdmin(roles) &&
                !await permissionResolver.HasPermissionAsync(callerId.Value, "Audit.View"))
                return Results.Forbid();

            var query = new AuditLogQuery(userId, actionType, isSuccess, from, to, page, pageSize);
            var result = await adminService.GetAuditLogsAsync(query);
            return Results.Ok(result);
        });

        return endpoints;
    }

    private static Guid? GetUserId(HttpContext context)
    {
        var claim = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }
}

// ---- Request DTOs ----
public record StatusRequest(bool IsActive);
public record UserRolesRequest(Guid RoleId, string Action); // Action: "assign" | "remove"
public record CreateRoleRequest(string Name, string? Description);
public record CreatePermissionRequest(string Name, string? Description);
