using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth.Repositories;

namespace Zhmdff.Auth;

public class UserRepository<TUser> : BaseRepository<TUser, TUser>, IUserRepository<TUser> where TUser : BaseAuthUser
{
    public UserRepository(AuthDbContext<TUser> context) : base(context)
    {
    }

    public override async Task<TUser?> GetByIdAsync(Guid id)
    {
        return await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Include(u => u.SocialAccounts)
            .AsSplitQuery()
            .FirstOrDefaultAsync(u => u.Id == id);
    }

    public virtual Task<TUser?> FindByIdAsync(Guid id) => base.GetByIdAsync(id);

    public virtual async Task<TUser?> GetByEmailAsync(string normalizedEmail)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
    }

    public virtual async Task<TUser?> GetByUsernameAsync(string normalizedUsername)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedUsername);
    }

    public virtual async Task<TUser?> GetByPhoneNumberAsync(string normalizedPhone)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.NormalizedPhoneNumber == normalizedPhone);
    }

    public virtual async Task<TUser?> GetByIdentifierAsync(string identifier)
    {
        var normalized = identifier.Trim().ToUpperInvariant();

        if (identifier.Contains('@'))
        {
            return await GetByEmailAsync(normalized);
        }

        if (IdentifierHelper.IsPhoneNumber(identifier))
        {
            var normalizedPhone = IdentifierHelper.NormalizePhone(identifier)!;
            return await GetByPhoneNumberAsync(normalizedPhone);
        }

        return await GetByUsernameAsync(normalized);
    }

    public virtual async Task<PagedResult<TUser>> GetAllAsync(int page = 1, int pageSize = 20, string? search = null)
    {
        var query = _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .AsNoTracking()
            .Where(u => !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim().ToLowerInvariant()}%";
            query = query.Where(u =>
                (u.NormalizedEmail != null && EF.Functions.Like(u.NormalizedEmail.ToLower(), s)) ||
                (u.NormalizedUserName != null && EF.Functions.Like(u.NormalizedUserName.ToLower(), s)) ||
                (u.FullName != null && EF.Functions.Like(u.FullName.ToLower(), s)));
        }

        return await GetPagedResultAsync(query.OrderByDescending(u => u.CreatedAt), page, pageSize);
    }

    public virtual async Task<bool> AnyWithRoleAsync(string roleName)
    {
        var normalized = roleName.Trim().ToUpperInvariant();
        return await _context.UserRoles
            .AnyAsync(ur => ur.Role.NormalizedName == normalized);
    }

    public override async Task<TUser> CreateAsync(TUser user)
    {
        return await base.CreateAsync(user);
    }

    public virtual async Task<TUser?> GetBySocialProviderAsync(string provider, string providerUserId)
    {
        return await _context.UserSocialAccounts
            .Where(sa => sa.Provider == provider && sa.ProviderUserId == providerUserId)
            .Select(sa => sa.User)
            .Cast<TUser>()
            .FirstOrDefaultAsync();
    }

    public virtual async Task LoadSocialAccountsAsync(TUser user)
    {
        await _context.Entry(user)
            .Collection(u => u.SocialAccounts)
            .LoadAsync();
    }
}
