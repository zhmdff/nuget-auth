



using System.Security.Claims;
using Microsoft.Extensions.Options;


namespace Zhmdff.Auth;

public class AdminService<TUser> : IAdminService where TUser : BaseAuthUser, new()
{
    private readonly IUserRepository<TUser> _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IAuditLogger _auditLogger;
    private readonly IAuthEventHandler _eventHandler;
    private readonly IPermissionResolver _permissionResolver;
    private readonly AuthDbContext<TUser> _context;
    private readonly AuthPackageOptions _options;

    public AdminService(
        IUserRepository<TUser> userRepository,
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IAuditLogRepository auditLogRepository,
        IAuditLogger auditLogger,
        IAuthEventHandler eventHandler,
        IPermissionResolver permissionResolver,
        AuthDbContext<TUser> context,
        IOptions<AuthPackageOptions> options)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _auditLogRepository = auditLogRepository;
        _auditLogger = auditLogger;
        _eventHandler = eventHandler;
        _permissionResolver = permissionResolver;
        _context = context;
        _options = options.Value;
    }

    // ---- Authorization Helper ----

    private async Task<Result> AuthorizeAsync(ClaimsPrincipal caller, string permission)
    {
        var roles = caller.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        if (_permissionResolver.IsSuperAdmin(roles)) return Result.Success();

        var userIdClaim = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var userId)) return Result.Failure("Unauthorized");

        if (await _permissionResolver.HasPermissionAsync(userId, permission))
            return Result.Success();

        return Result.Failure("Forbidden");
    }

    private Guid? GetUserId(ClaimsPrincipal caller)
    {
        var claim = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }

    // ---- Users ----

    public async Task<Result<AdminUserListResult>> GetUsersAsync(ClaimsPrincipal caller, int page, int pageSize, string? search)
    {
        var auth = await AuthorizeAsync(caller, "Users.Read");
        if (!auth.Succeeded) return Result<AdminUserListResult>.Failure(auth.Error!);

        var users = await _userRepository.GetAllAsync(page, pageSize, search);
        var total = await _userRepository.CountAsync(search);

        var dtos = users.Select(u => UserDto.FromUser(u,
            u.UserRoles.Select(ur => ur.Role?.Name).Where(n => n != null).Cast<string>()));

        return Result<AdminUserListResult>.Success(new AdminUserListResult(dtos, total, page, pageSize));
    }

    public async Task<Result> SetUserStatusAsync(ClaimsPrincipal caller, Guid userId, bool isActive, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Users.Write");
        if (!auth.Succeeded) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return Result.Failure("UserNotfound");

        user.IsActive = isActive;
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        var action = isActive ? "UserActivated" : "UserDeactivated";
        await _auditLogger.LogAsync(action, true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<Result> SoftDeleteUserAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Users.Write");
        if (!auth.Succeeded) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return Result.Failure("UserNotFound");

        user.IsDeleted = true;
        user.IsActive = false;
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        await _auditLogger.LogAsync("UserSoftDeleted", true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<Result> AssignRoleToUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Assign");
        if (!auth.Succeeded) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (user == null || role == null) return Result.Failure("NotFound");

        if (!_options.Role.AllowMultipleRoles)
        {
            var existingRoles = await _roleRepository.GetRoleNamesByUserIdAsync(userId);
            foreach (var roleName in existingRoles)
            {
                var r = await _roleRepository.GetByNameAsync(roleName.ToUpperInvariant());
                if (r != null)
                {
                    await _roleRepository.RemoveRoleFromUserAsync(userId, r.Id);
                }
            }
        }

        await _roleRepository.AssignRoleToUserAsync(userId, roleId, performedByUserId);

        await _auditLogger.LogAsync("RoleAssigned", true, "User", userId.ToString(),
            null, performedByUserId, null, null);
        await _eventHandler.OnRoleAssignedAsync(user, role.Name);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<Result> RemoveRoleFromUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Assign"); // Use appropriate permission
        if (!auth.Succeeded) return auth;

        await _roleRepository.RemoveRoleFromUserAsync(userId, roleId);
        await _auditLogger.LogAsync("RoleRemoved", true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    // ---- Roles ----

    public async Task<Result<IEnumerable<Role>>> GetRolesAsync(ClaimsPrincipal caller)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Read");
        if (!auth.Succeeded) return Result<IEnumerable<Role>>.Failure(auth.Error!);

        var roles = await _roleRepository.GetAllAsync();
        return Result<IEnumerable<Role>>.Success(roles);
    }

    public async Task<Result<Role>> CreateRoleAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Succeeded) return Result<Role>.Failure(auth.Error!);

        var role = new Role
        {
            Name = name.Trim(),
            NormalizedName = name.Trim().ToUpperInvariant(),
            Description = description,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };

        await _roleRepository.CreateAsync(role);
        await _auditLogger.LogAsync("RoleCreated", true, "Role", role.Id.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result<Role>.Success(role);
    }

    public async Task<Result> AssignPermissionToRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Succeeded) return auth;

        await _roleRepository.AssignPermissionAsync(roleId, permissionId);
        await _auditLogger.LogAsync("PermissionAssignedToRole", true, "RolePermission",
            $"{roleId}:{permissionId}", null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<Result> RemovePermissionFromRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Succeeded) return auth;

        await _roleRepository.RemovePermissionAsync(roleId, permissionId);
        await _auditLogger.LogAsync("PermissionRemovedFromRole", true, "RolePermission",
            $"{roleId}:{permissionId}", null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result.Success();
    }

    // ---- Permissions ----

    public async Task<Result<IEnumerable<Permission>>> GetPermissionsAsync(ClaimsPrincipal caller)
    {
        var auth = await AuthorizeAsync(caller, "Permissions.Read");
        if (!auth.Succeeded) return Result<IEnumerable<Permission>>.Failure(auth.Error!);

        var permissions = await _permissionRepository.GetAllAsync();
        return Result<IEnumerable<Permission>>.Success(permissions);
    }

    public async Task<Result<Permission>> CreatePermissionAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Permissions.Create");
        if (!auth.Succeeded) return Result<Permission>.Failure(auth.Error!);

        var parts = name.Split('.', 2);
        var permission = new Permission
        {
            Name = name.Trim(),
            NormalizedName = name.Trim().ToUpperInvariant(),
            Description = description,
            Resource = parts.Length > 0 ? parts[0] : null,
            Action = parts.Length > 1 ? parts[1] : null,
            CreatedAt = DateTime.UtcNow
        };

        await _permissionRepository.CreateAsync(permission);
        await _auditLogger.LogAsync("PermissionCreated", true, "Permission",
            permission.Id.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return Result<Permission>.Success(permission);
    }

    // ---- Audit ----

    public async Task<Result<AuditLogQueryResult>> GetAuditLogsAsync(ClaimsPrincipal caller, AuditLogQuery query)
    {
        var auth = await AuthorizeAsync(caller, "Audit.View");
        if (!auth.Succeeded) return Result<AuditLogQueryResult>.Failure(auth.Error!);

        var logs = await _auditLogRepository.QueryAsync(query);
        var total = await _auditLogRepository.CountAsync(query);
        return Result<AuditLogQueryResult>.Success(new AuditLogQueryResult(logs, total, query.Page, query.PageSize));
    }
}
