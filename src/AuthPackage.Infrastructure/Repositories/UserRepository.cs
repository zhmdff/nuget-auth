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

    public virtual async Task<TUser?> GetByIdAsync(int id)
    {
        return await _context.Users.FindAsync(id);
    }

    public virtual async Task<TUser?> GetByEmailAsync(string email)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
    }

    public virtual async Task<TUser?> GetByUsernameAsync(string username)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
    }

    public virtual async Task<TUser?> GetByPhoneNumberAsync(string phoneNumber)
    {
        return await _context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
    }

    public virtual async Task<TUser?> GetByIdentifierAsync(string identifier)
    {
        return await _context.Users.FirstOrDefaultAsync(u => 
            u.Email == identifier || 
            u.Username == identifier || 
            u.PhoneNumber == identifier);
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

    public virtual async Task DeleteAsync(int id)
    {
        var user = await GetByIdAsync(id);
        if (user != null)
        {
            _context.Users.Remove(user);
        }
    }
}
