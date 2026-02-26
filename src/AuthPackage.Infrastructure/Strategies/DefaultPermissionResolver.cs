using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;

namespace AuthPackage.Infrastructure.Strategies;

public class DefaultPermissionResolver : IPermissionResolver
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;

    public DefaultPermissionResolver(IRoleRepository roleRepository, IPermissionRepository permissionRepository)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
    }

    public async Task<bool> HasPermissionAsync(Guid userId, string permission)
    {
        var roles = await _roleRepository.GetRoleNamesByUserIdAsync(userId);
        if (IsSuperAdmin(roles)) return true;

        var userPermissions = await _permissionRepository.GetByUserIdAsync(userId);
        return userPermissions.Any(p =>
            string.Equals(p.Name, permission, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IEnumerable<string>> GetPermissionsAsync(Guid userId)
    {
        var roles = await _roleRepository.GetRoleNamesByUserIdAsync(userId);
        if (IsSuperAdmin(roles))
        {
            // SuperAdmin gets all permissions
            var all = await _permissionRepository.GetAllAsync();
            return all.Select(p => p.Name);
        }

        var userPermissions = await _permissionRepository.GetByUserIdAsync(userId);
        return userPermissions.Select(p => p.Name).Distinct();
    }

    public bool IsSuperAdmin(IEnumerable<string> roles)
    {
        return roles.Any(r => string.Equals(r, SuperAdminOptions.RoleName, StringComparison.OrdinalIgnoreCase));
    }
}
