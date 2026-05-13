namespace Zhmdff.Auth;

public class DefaultPermissionResolver : IPermissionResolver
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly SuperAdminOptions _superAdminOptions;

    public DefaultPermissionResolver(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        SuperAdminOptions superAdminOptions)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _superAdminOptions = superAdminOptions;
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

    public bool IsSuperAdmin(BaseAuthUser user)
    {
        if (string.Equals(user.UserName, _superAdminOptions.Username, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(user.Email, _superAdminOptions.Email, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public async Task<bool> IsSuperAdminAsync(BaseAuthUser user)
    {
        if (IsSuperAdmin(user)) return true;
        var roles = await _roleRepository.GetRoleNamesByUserIdAsync(user.Id);
        return IsSuperAdmin(roles);
    }
}