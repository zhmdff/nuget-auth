using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class AdminService<TUser> : BaseAuthService<TUser>, IAdminService where TUser : BaseAuthUser, new()
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IAuditLogger _auditLogger;
    private readonly RoleOptions _roleOptions;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IDeviceTrustTokenRepository _deviceTrustTokenRepository;

    public AdminService(
        AuthServiceDependencies<TUser> deps,
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IAuditLogRepository auditLogRepository,
        IAuditLogger auditLogger,
        RoleOptions roleOptions,
        IDeviceTrustTokenRepository deviceTrustTokenRepository,
        ILogger<AdminService<TUser>> logger) : base(deps, logger)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _auditLogRepository = auditLogRepository;
        _auditLogger = auditLogger;
        _roleOptions = roleOptions;
        _refreshTokenRepository = deps.RefreshTokenRepository;
        _deviceTrustTokenRepository = deviceTrustTokenRepository;
    }

    // ---- Authorization Helper ----

    private async Task<Result> AuthorizeAsync(ClaimsPrincipal caller, string permission)
    {
        if (!caller.Identity?.IsAuthenticated ?? true)
        {
            _logger.LogWarning("Authorization failed: User is not authenticated.");
            return Result.Failure("Unauthorized");
        }

        var roles = caller.FindAll(ClaimTypes.Role).Select(c => c.Value)
            .Concat(caller.FindAll("role").Select(c => c.Value)) // Fallback for standard JWT 'role' claim
            .Distinct()
            .ToList();

        if (_permissionResolver.IsSuperAdmin(roles)) return Result.Succeeded();

        var userIdClaim = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                         ?? caller.FindFirst("sub")?.Value; // Fallback for standard JWT 'sub' claim

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            _logger.LogWarning("Authorization failed: Missing or invalid User ID claim.");
            return Result.Failure("Unauthorized");
        }

        if (await _permissionResolver.HasPermissionAsync(userId, permission))
            return Result.Succeeded();

        _logger.LogWarning("Authorization failed: User {UserId} does not have permission {Permission}.", userId, permission);
        return Result.Failure("Forbidden");
    }

    private Guid? GetUserId(ClaimsPrincipal caller)
    {
        var claim = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }

    // ---- Users ----

    public async Task<Result<PagedResult<UserDto>>> GetUsersAsync(ClaimsPrincipal caller, int page, int pageSize, string? search)
    {
        var auth = await AuthorizeAsync(caller, "Users.Read");
        if (!auth.Success) return Result<PagedResult<UserDto>>.Failure(auth.ErrorMessage!);

        var pagedUsers = await _userRepository.GetAllAsync(page, pageSize, search);

        var dtos = pagedUsers.Items.Select(u => UserDto.FromUser(u,
            u.UserRoles.Select(ur => ur.Role?.Name).Where(n => n != null).Cast<string>()));

        return Result<PagedResult<UserDto>>.Succeeded(new PagedResult<UserDto>(dtos, pagedUsers.TotalCount, page, pageSize));
    }

    public async Task<Result> SetUserStatusAsync(ClaimsPrincipal caller, Guid userId, bool isActive, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Users.Write");
        if (!auth.Success) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return Result.Failure("UserNotfound");

        user.IsActive = isActive;

        var action = isActive ? "UserActivated" : "UserDeactivated";
        
        await _auditLogger.LogAsync(
            action, 
            true, 
            "User", 
            userId.ToString(), 
            null, 
            performedByUserId, 
            null, 
            null,
            user.Email ?? user.UserName,
            null,
            false);

        await _unitOfWork.SaveChangesAsync();
        if (!isActive) await EndSessionsAsync(userId, "USER_DEACTIVATED");
        return Result.Succeeded();
    }

    public async Task<Result> DisableTwoFactorAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Users.Write");
        if (!auth.Success) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted) return Result.Failure("UserNotFound");

        // Otherwise anyone who may edit users could weaken the login of the highest account.
        var callerRoles = caller.FindAll(ClaimTypes.Role).Concat(caller.FindAll("role")).Select(c => c.Value);
        if (await _permissionResolver.IsSuperAdminAsync(user) && !_permissionResolver.IsSuperAdmin(callerRoles)) return Result.Failure("Forbidden");

        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        await _auditLogger.LogAsync("TwoFactorDisabledByAdmin", true, "User", userId.ToString(), null, performedByUserId, null, null, user.Email ?? user.UserName, null, false);
        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }

    private async Task EndSessionsAsync(Guid userId, string reason)
    {
        await _refreshTokenRepository.RevokeAllForUserAsync(userId, reason);
        await _deviceTrustTokenRepository.RevokeAllForUserAsync(userId);
    }

    public async Task<Result> SoftDeleteUserAsync(ClaimsPrincipal caller, Guid userId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Users.Write");
        if (!auth.Success) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return Result.Failure("UserNotFound");

        user.IsDeleted = true;
        user.IsActive = false;

        await _auditLogger.LogAsync(
            "UserSoftDeleted", 
            true, 
            "User", 
            userId.ToString(), 
            null, 
            performedByUserId, 
            null, 
            null,
            user.Email ?? user.UserName,
            null,
            false);

        await _unitOfWork.SaveChangesAsync();
        await EndSessionsAsync(userId, "USER_DELETED");
        return Result.Succeeded();
    }

    public async Task<Result> AssignRoleToUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Assign");
        if (!auth.Success) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (user == null || role == null) return Result.Failure("NotFound");

        if (!_roleOptions.AllowMultipleRoles)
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

        var details = new Dictionary<string, string?>
        {
            ["RoleName"] = role.Name,
            ["RoleId"] = roleId.ToString()
        };

        await _auditLogger.LogAsync(
            "RoleAssigned", 
            true, 
            "User", 
            userId.ToString(),
            null, 
            performedByUserId, 
            null, 
            null,
            user.Email ?? user.UserName,
            details,
            false);

        await _eventHandler.OnRoleAssignedAsync(user, role.Name);
        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }

    public async Task<Result> RemoveRoleFromUserAsync(ClaimsPrincipal caller, Guid userId, Guid roleId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Assign");
        if (!auth.Success) return auth;

        var user = await _userRepository.GetByIdAsync(userId);
        var role = await _roleRepository.GetByIdAsync(roleId);
        
        await _roleRepository.RemoveRoleFromUserAsync(userId, roleId);
        
        var details = new Dictionary<string, string?>
        {
            ["RoleName"] = role?.Name,
            ["RoleId"] = roleId.ToString()
        };

        await _auditLogger.LogAsync(
            "RoleRemoved", 
            true, 
            "User", 
            userId.ToString(), 
            null, 
            performedByUserId, 
            null, 
            null,
            user?.Email ?? user?.UserName,
            details,
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }

    // ---- Roles ----

    public async Task<Result<IEnumerable<Role>>> GetRolesAsync(ClaimsPrincipal caller)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Read");
        if (!auth.Success) return Result<IEnumerable<Role>>.Failure(auth.ErrorMessage!);

        var roles = await _roleRepository.GetAllAsync();
        return Result<IEnumerable<Role>>.Succeeded(roles);
    }

    public async Task<Result<Role>> CreateRoleAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Success) return Result<Role>.Failure(auth.ErrorMessage!);

        var role = new Role
        {
            Name = name.Trim(),
            NormalizedName = name.Trim().ToUpperInvariant(),
            Description = description,
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };

        await _roleRepository.CreateAsync(role);
        
        var details = new Dictionary<string, string?>
        {
            ["RoleName"] = role.Name,
            ["Description"] = role.Description
        };

        await _auditLogger.LogAsync(
            "RoleCreated", 
            true, 
            "Role", 
            role.Id.ToString(), 
            null, 
            performedByUserId, 
            null, 
            null,
            null,
            details,
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result<Role>.Succeeded(role);
    }

    public async Task<Result> AssignPermissionToRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Success) return auth;

        await _roleRepository.AssignPermissionAsync(roleId, permissionId);
        
        var details = new Dictionary<string, string?>
        {
            ["RoleId"] = roleId.ToString(),
            ["PermissionId"] = permissionId.ToString()
        };

        await _auditLogger.LogAsync(
            "PermissionAssignedToRole", 
            true, 
            "RolePermission",
            $"{roleId}:{permissionId}", 
            null, 
            performedByUserId, 
            null, 
            null,
            null,
            details,
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }

    public async Task<Result> RemovePermissionFromRoleAsync(ClaimsPrincipal caller, Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Roles.Create");
        if (!auth.Success) return auth;

        await _roleRepository.RemovePermissionAsync(roleId, permissionId);
        
        var details = new Dictionary<string, string?>
        {
            ["RoleId"] = roleId.ToString(),
            ["PermissionId"] = permissionId.ToString()
        };

        await _auditLogger.LogAsync(
            "PermissionRemovedFromRole", 
            true, 
            "RolePermission",
            $"{roleId}:{permissionId}", 
            null, 
            performedByUserId, 
            null, 
            null,
            null,
            details,
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }

    // ---- Permissions ----

    public async Task<Result<IEnumerable<Permission>>> GetPermissionsAsync(ClaimsPrincipal caller)
    {
        var auth = await AuthorizeAsync(caller, "Permissions.Read");
        if (!auth.Success) return Result<IEnumerable<Permission>>.Failure(auth.ErrorMessage!);

        var permissions = await _permissionRepository.GetAllAsync();
        return Result<IEnumerable<Permission>>.Succeeded(permissions);
    }

    public async Task<Result<Permission>> CreatePermissionAsync(ClaimsPrincipal caller, string name, string? description, Guid performedByUserId)
    {
        var auth = await AuthorizeAsync(caller, "Permissions.Create");
        if (!auth.Success) return Result<Permission>.Failure(auth.ErrorMessage!);

        var normalizedName = name.Trim().ToUpperInvariant();
        var existing = await _permissionRepository.GetByNameAsync(normalizedName);
        if (existing != null)
        {
            return Result<Permission>.Failure("PermissionAlreadyExists");
        }

        var parts = name.Split('.', 2);
        var permission = new Permission
        {
            Name = name.Trim(),
            NormalizedName = normalizedName,
            Description = description,
            Resource = parts.Length > 0 ? parts[0] : null,
            Action = parts.Length > 1 ? parts[1] : null,
            CreatedAt = DateTime.UtcNow
        };

        await _permissionRepository.CreateAsync(permission);
        
        var details = new Dictionary<string, string?>
        {
            ["PermissionName"] = permission.Name,
            ["Resource"] = permission.Resource,
            ["Action"] = permission.Action
        };

        await _auditLogger.LogAsync(
            "PermissionCreated", 
            true, 
            "Permission",
            permission.Id.ToString(), 
            null, 
            performedByUserId, 
            null, 
            null,
            null,
            details,
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result<Permission>.Succeeded(permission);
    }

    // ---- Audit ----

    public async Task<Result<PagedResult<AuditLog>>> GetAuditLogsAsync(ClaimsPrincipal caller, AuditLogQuery query)
    {
        var auth = await AuthorizeAsync(caller, "Audit.View");
        if (!auth.Success) return Result<PagedResult<AuditLog>>.Failure(auth.ErrorMessage!);

        var pagedLogs = await _auditLogRepository.QueryAsync(query);
        return Result<PagedResult<AuditLog>>.Succeeded(pagedLogs);
    }
}