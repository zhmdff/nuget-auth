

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
    /// <param name="mapPermissionListRoute">
    /// When false, skips <c>GET /admin/permissions</c> so the host can register a richer catalog endpoint.
    /// </param>
    public static IEndpointRouteBuilder MapAdminEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
        => endpoints.MapAdminEndpoints<TUser>(mapPermissionListRoute: true);

    public static IEndpointRouteBuilder MapAdminEndpoints<TUser>(
        this IEndpointRouteBuilder endpoints,
        bool mapPermissionListRoute)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroupCompat("/admin")
            .RequireAuthorization();

        // Helper to convert Result to IResult
        IResult ToHttpResult(Result result) => result.Success ? Results.Ok() : HandleFailure(result);
        IResult ToHttpResultT<T>(Result<T> result) => result.Success ? Results.Ok(result.Data) : HandleFailure(result);

        IResult HandleFailure(Result result) => result.ErrorMessage switch
        {
            "Forbidden" => Results.Forbid(),
            "Unauthorized" => Results.Unauthorized(),
            "NotFound" or "UserNotFound" => Results.NotFound(),
            _ => Results.BadRequest(new { ErrorMessage = result.ErrorMessage })
        };

        // ---- Users ----

        group.MapGet("/users", async Task<IResult> (
            IAdminService adminService,
            HttpContext context,
            int? page,
            int? pageSize,
            string? search) =>
        {
            var result = await adminService.GetUsersAsync(context.User, page ?? 1, pageSize ?? 10, search);
            return ToHttpResultT(result);
        });

        group.MapPatch("/users/{id:guid}/status", async Task<IResult> (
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

        group.MapDelete("/users/{id:guid}", async Task<IResult> (
            Guid id,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.SoftDeleteUserAsync(context.User, id, userId.Value);
            return ToHttpResult(result);
        });

        group.MapDelete("/users/{id:guid}/mfa", async Task<IResult> (
            Guid id,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.DisableTwoFactorAsync(context.User, id, userId.Value);
            return ToHttpResult(result);
        });

        group.MapPatch("/users/{id:guid}/roles", async Task<IResult> (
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

        group.MapGet("/roles", async Task<IResult> (
            IAdminService adminService,
            HttpContext context) =>
        {
            var result = await adminService.GetRolesAsync(context.User);
            return ToHttpResultT(result);
        });

        group.MapPost("/roles", async Task<IResult> (
            CreateRoleRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.CreateRoleAsync(context.User, body.Name, body.Description, userId.Value);
            return result.Success ? Results.Created($"/admin/roles/{result.Data!.Id}", result.Data) : HandleFailure(result);
        });

        group.MapPost("/roles/{roleId:guid}/permissions/{permissionId:guid}", async Task<IResult> (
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

        group.MapDelete("/roles/{roleId:guid}/permissions/{permissionId:guid}", async Task<IResult> (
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

        if (mapPermissionListRoute)
        {
            group.MapGet("/permissions", async Task<IResult> (
                IAdminService adminService,
                HttpContext context) =>
            {
                var result = await adminService.GetPermissionsAsync(context.User);
                return ToHttpResultT(result);
            });
        }

        group.MapPost("/permissions", async Task<IResult> (
            CreatePermissionRequest body,
            IAdminService adminService,
            HttpContext context) =>
        {
            var userId = GetUserId(context);
            if (userId == null) return Results.Unauthorized();

            var result = await adminService.CreatePermissionAsync(context.User, body.Name, body.Description, userId.Value);
            return result.Success ? Results.Created($"/admin/permissions/{result.Data!.Id}", result.Data) : HandleFailure(result);
        });

        // ---- Audit ----

        group.MapGet("/audit", async Task<IResult> (
            IAdminService adminService,
            HttpContext context,
            Guid? userId,
            string? actionType,
            string? entityName,
            string? entityId,
            string? ipAddress,
            string? identifier,
            bool? isSuccess,
            DateTime? from,
            DateTime? to,
            int? page,
            int? pageSize) =>
        {
            var query = new AuditLogQuery(
                UserId: userId,
                ActionType: actionType,
                EntityName: entityName,
                EntityId: entityId,
                IPAddress: ipAddress,
                Identifier: identifier,
                IsSuccess: isSuccess,
                From: from,
                To: to,
                Page: page ?? 1,
                PageSize: pageSize ?? 10);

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
