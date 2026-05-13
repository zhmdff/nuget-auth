using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class PermissionRepository<TUser> : BaseRepository<Permission, TUser>, IPermissionRepository where TUser : BaseAuthUser
{
    public PermissionRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public override async Task<Permission?> GetByIdAsync(Guid id)
    {
        return await _context.Permissions.FindAsync(id);
    }

    public async Task<Permission?> GetByNameAsync(string normalizedName)
    {
        return await _context.Permissions
            .FirstOrDefaultAsync(p => p.NormalizedName == normalizedName);
    }

    public async Task<IEnumerable<Permission>> GetAllAsync()
    {
        return await _context.Permissions
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToListAsync();
    }

    public async Task<IEnumerable<Permission>> GetByUserIdAsync(Guid userId)
    {
        return await _context.UserRoles
            .Where(ur => ur.UserId == userId)
            .SelectMany(ur => ur.Role.RolePermissions.Select(rp => rp.Permission))
            .Distinct()
            .ToListAsync();
    }

    public override async Task<Permission> CreateAsync(Permission permission)
    {
        return await base.CreateAsync(permission);
    }

    public async Task DeleteAsync(Guid id)
    {
        var permission = await _context.Permissions.FindAsync(id);
        if (permission != null)
        {
            await base.DeleteAsync(permission);
        }
    }
}
