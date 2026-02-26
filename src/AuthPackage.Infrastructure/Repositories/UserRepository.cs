using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthPackage.Infrastructure.Repositories;

public class UserRepository<TUser> : IUserRepository<TUser> where TUser : BaseAuthUser
{
    protected readonly AuthDbContext<TUser> _context;

    public UserRepository(AuthDbContext<TUser> context)
    {
        _context = context;
    }

    public virtual async Task<TUser?> GetByIdAsync(Guid id)
    {
        return await _context.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id);
    }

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

        if (IsPhoneNumber(identifier))
        {
            var normalizedPhone = NormalizePhone(identifier);
            return await GetByPhoneNumberAsync(normalizedPhone);
        }

        return await GetByUsernameAsync(normalized);
    }

    public virtual async Task<IEnumerable<TUser>> GetAllAsync(int page = 1, int pageSize = 20, string? search = null)
    {
        var query = _context.Users.Where(u => !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                (u.NormalizedEmail != null && u.NormalizedEmail.Contains(s)) ||
                (u.NormalizedUserName != null && u.NormalizedUserName.Contains(s)) ||
                (u.FullName != null && u.FullName.ToUpper().Contains(s)));
        }

        return await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public virtual async Task<int> CountAsync(string? search = null)
    {
        var query = _context.Users.Where(u => !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                (u.NormalizedEmail != null && u.NormalizedEmail.Contains(s)) ||
                (u.NormalizedUserName != null && u.NormalizedUserName.Contains(s)) ||
                (u.FullName != null && u.FullName.ToUpper().Contains(s)));
        }

        return await query.CountAsync();
    }

    public virtual async Task<bool> AnyWithRoleAsync(string roleName)
    {
        var normalized = roleName.Trim().ToUpperInvariant();
        return await _context.UserRoles
            .AnyAsync(ur => ur.Role.NormalizedName == normalized);
    }

    public virtual async Task<TUser> CreateAsync(TUser user)
    {
        _context.Users.Add(user);
        return user;
    }

    public virtual async Task UpdateAsync(TUser user)
    {
        _context.Users.Update(user);
    }

    private static bool IsPhoneNumber(string s)
    {
        var stripped = s.Replace("+", "").Replace("-", "").Replace(" ", "");
        return stripped.Length >= 7 && stripped.All(char.IsDigit);
    }

    private static string NormalizePhone(string phone)
    {
        // Strip non-digit chars except leading +
        var result = new System.Text.StringBuilder();
        foreach (var c in phone)
        {
            if (c == '+' || char.IsDigit(c)) result.Append(c);
        }
        return result.ToString();
    }
}
