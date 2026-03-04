using AuthPackage.Core.DTOs;
using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Infrastructure.Data;
using Microsoft.Extensions.Options;
using AuthPackage.Core.Options;

namespace AuthPackage.Infrastructure.Services;

public class AdminService<TUser> : IAdminService where TUser : BaseAuthUser, new()
{
    private readonly IUserRepository<TUser> _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IAuditLogger _auditLogger;
    private readonly IAuthEventHandler _eventHandler;
    private readonly AuthDbContext<TUser> _context;
    private readonly AuthPackageOptions _options;

    public AdminService(
        IUserRepository<TUser> userRepository,
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IAuditLogRepository auditLogRepository,
        IAuditLogger auditLogger,
        IAuthEventHandler eventHandler,
        AuthDbContext<TUser> context,
        IOptions<AuthPackageOptions> options)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _auditLogRepository = auditLogRepository;
        _auditLogger = auditLogger;
        _eventHandler = eventHandler;
        _context = context;
        _options = options.Value;
    }

    // ---- Users ----

    public async Task<AdminUserListResult> GetUsersAsync(int page, int pageSize, string? search)
    {
        var users = await _userRepository.GetAllAsync(page, pageSize, search);
        var total = await _userRepository.CountAsync(search);

        var dtos = users.Select(u => UserDto.FromUser(u,
            u.UserRoles.Select(ur => ur.Role?.Name).Where(n => n != null).Cast<string>()));

        return new AdminUserListResult(dtos, total, page, pageSize);
    }

    public async Task<bool> SetUserStatusAsync(Guid userId, bool isActive, Guid performedByUserId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return false;

        user.IsActive = isActive;
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        var action = isActive ? "UserActivated" : "UserDeactivated";
        await _auditLogger.LogAsync(action, true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SoftDeleteUserAsync(Guid userId, Guid performedByUserId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return false;

        user.IsDeleted = true;
        user.IsActive = false;
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        await _auditLogger.LogAsync("UserSoftDeleted", true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AssignRoleToUserAsync(Guid userId, Guid roleId, Guid performedByUserId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (user == null || role == null) return false;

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
        return true;
    }

    public async Task<bool> RemoveRoleFromUserAsync(Guid userId, Guid roleId, Guid performedByUserId)
    {
        await _roleRepository.RemoveRoleFromUserAsync(userId, roleId);
        await _auditLogger.LogAsync("RoleRemoved", true, "User", userId.ToString(), null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return true;
    }

    // ---- Roles ----

    public async Task<IEnumerable<Role>> GetRolesAsync()
    {
        return await _roleRepository.GetAllAsync();
    }

    public async Task<Role> CreateRoleAsync(string name, string? description, Guid performedByUserId)
    {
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
        return role;
    }

    public async Task<bool> AssignPermissionToRoleAsync(Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        await _roleRepository.AssignPermissionAsync(roleId, permissionId);
        await _auditLogger.LogAsync("PermissionAssignedToRole", true, "RolePermission",
            $"{roleId}:{permissionId}", null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RemovePermissionFromRoleAsync(Guid roleId, Guid permissionId, Guid performedByUserId)
    {
        await _roleRepository.RemovePermissionAsync(roleId, permissionId);
        await _auditLogger.LogAsync("PermissionRemovedFromRole", true, "RolePermission",
            $"{roleId}:{permissionId}", null, performedByUserId, null, null);
        await _context.SaveChangesAsync();
        return true;
    }

    // ---- Permissions ----

    public async Task<IEnumerable<Permission>> GetPermissionsAsync()
    {
        return await _permissionRepository.GetAllAsync();
    }

    public async Task<Permission> CreatePermissionAsync(string name, string? description, Guid performedByUserId)
    {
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
        return permission;
    }

    // ---- Audit ----

    public async Task<AuditLogQueryResult> GetAuditLogsAsync(AuditLogQuery query)
    {
        var logs = await _auditLogRepository.QueryAsync(query);
        var total = await _auditLogRepository.CountAsync(query);
        return new AuditLogQueryResult(logs, total, query.Page, query.PageSize);
    }
}
