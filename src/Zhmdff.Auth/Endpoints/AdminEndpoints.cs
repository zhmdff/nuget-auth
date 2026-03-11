

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;

namespace Zhmdff.Auth;

public static class AdminEndpoints
{
    /// <summary>
    /// Maps /admin/* endpoints. All routes require authentication.
    /// SuperAdmin bypasses permission checks automatically via IPermissionResolver.
    /// </summary>
    public static IEndpointRouteBuilder MapAdminEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroup("/admin")
            .RequireAuthorization();

        // Helper to convert Result to IResult
        IResult ToHttpResult(Result result) => result.Succeeded ? Results.Ok() : HandleFailure(result);
        IResult ToHttpResultT<T>(Result<T> result) => result.Succeeded ? Results.Ok(result.Data) : HandleFailure(result);

        IResult HandleFailure(Result result) => result.Error switch
        {
            "Forbidden" => Results.Forbid(),
            "Unauthorized" => Results.Unauthorized(),
            "NotFound" or "UserNotFound" => Results.NotFound(),
            _ => Results.BadRequest(new { error = result.Error })
        };

        // ---- Users ----

        group.MapGet("/users", async (
            IAdminService adminService,
            HttpContext context,
            int page = 1,
            int pageSize = 20,
            string? search = null) =>
        {
            var result = await adminService.GetUsersAsync(context.User, page, pageSize, search);
            return ToHttpResultT(result);
        });

        group.MapPatch("/users/{id:guid}/status", async (
            Guid id,
            SetUserStatusRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.SetUserStatusAsync(context.User, id, body.IsActive, userId.Value);
            return ToHttpResult(result);
        });

        group.MapDelete("/users/{id:guid}", async (
            Guid id,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.SoftDeleteUserAsync(context.User, id, userId.Value);
            return ToHttpResult(result);
        });

        group.MapPatch("/users/{id:guid}/roles", async (
            Guid id,
            UserRolesRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            Result result;
            if (body.Action == RoleAction.Assign)
                result = await adminService.AssignRoleToUserAsync(context.User, id, body.RoleId, userId.Value);
            else
                result = await adminService.RemoveRoleFromUserAsync(context.User, id, body.RoleId, userId.Value);

            return ToHttpResult(result);
        });

        // ---- Roles ----

        group.MapGet("/roles", async (
            IAdminService adminService,
            HttpContext context) =>
        {
            var result = await adminService.GetRolesAsync(context.User);
            return ToHttpResultT(result);
        });

        group.MapPost("/roles", async (
            CreateRoleRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.CreateRoleAsync(context.User, body.Name, body.Description, userId.Value);
            return result.Succeeded ? Results.Created($"/admin/roles/{result.Data!.Id}", result.Data) : HandleFailure(result);
        });

        group.MapPost("/roles/{roleId:guid}/permissions/{permissionId:guid}", async (
            Guid roleId,
            Guid permissionId,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.AssignPermissionToRoleAsync(context.User, roleId, permissionId, userId.Value);
            return ToHttpResult(result);
        });

        group.MapDelete("/roles/{roleId:guid}/permissions/{permissionId:guid}", async (
            Guid roleId,
            Guid permissionId,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.RemovePermissionFromRoleAsync(context.User, roleId, permissionId, userId.Value);
            return ToHttpResult(result);
        });

        // ---- Permissions ----

        group.MapGet("/permissions", async (
            IAdminService adminService,
            HttpContext context) =>
        {
            var result = await adminService.GetPermissionsAsync(context.User);
            return ToHttpResultT(result);
        });

        group.MapPost("/permissions", async (
            CreatePermissionRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.CreatePermissionAsync(context.User, body.Name, body.Description, userId.Value);
            return result.Succeeded ? Results.Created($"/admin/permissions/{result.Data!.Id}", result.Data) : HandleFailure(result);
        });

        // ---- Audit ----

        group.MapGet("/audit", async (
            IAdminService adminService,
            HttpContext context,
            Guid? userId = null,
            string? actionType = null,
            bool? isSuccess = null,
            DateTime? from = null,
            DateTime? to = null,
            int page = 1,
            int pageSize = 50) =>
        {
            var query = new AuditLogQuery(userId, actionType, isSuccess, from, to, page, pageSize);
            var result = await adminService.GetAuditLogsAsync(context.User, query);
            return ToHttpResultT(result);
        });

        return endpoints;
    }

    private static Guid? GetUserId(HttpContext context)
    {
        var claim = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }
}
