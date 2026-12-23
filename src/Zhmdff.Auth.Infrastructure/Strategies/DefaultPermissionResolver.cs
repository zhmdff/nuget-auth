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
        if (IsSuperAdmin(roles)) return Enumerable.Empty<string>();

        var userPermissions = await _permissionRepository.GetByUserIdAsync(userId);
        return userPermissions.Select(p => p.Name).Distinct();
    }

    public bool IsSuperAdmin(IEnumerable<string> roles)
    {
        return roles.Any(r => string.Equals(r, SuperAdminOptions.RoleName, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsSuperAdmin(BaseAuthUser user) =>
        Matches(user.Email, _superAdminOptions.Email) | Matches(user.UserName, _superAdminOptions.Username);

    private static bool Matches(string? value, string? configured)
    {
        // Without this, a setting left empty would match every user who has no value either.
        if (string.IsNullOrWhiteSpace(configured)) return false;

        const int MaxLength = 512;
        var actual = System.Text.Encoding.UTF8.GetBytes(value?.ToUpperInvariant() ?? "");
        var expected = System.Text.Encoding.UTF8.GetBytes(configured.ToUpperInvariant());
        Array.Resize(ref actual, MaxLength);
        Array.Resize(ref expected, MaxLength);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public async Task<bool> IsSuperAdminAsync(BaseAuthUser user)
    {
        if (IsSuperAdmin(user)) return true;
        var roles = await _roleRepository.GetRoleNamesByUserIdAsync(user.Id);
        return IsSuperAdmin(roles);
    }
}