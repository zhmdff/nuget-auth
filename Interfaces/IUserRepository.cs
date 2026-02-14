using AuthPackage.Entities;

namespace AuthPackage.Interfaces
{
    public interface IUserRepository<TUser> where TUser : BaseUser
    {
        Task<TUser?> GetByIdAsync(int id);
        Task<TUser?> GetByEmailAsync(string email);
        Task<TUser?> GetByUsernameAsync(string username);
        Task<TUser?> GetByPhoneNumberAsync(string phoneNumber);
        Task<TUser?> GetByIdentifierAsync(string identifier); // Email, Username, or Phone
        Task<TUser?> ValidateCredentialsAsync(string identifier, string password);
        Task<TUser> CreateAsync(TUser user);
        Task UpdateAsync(TUser user);
        Task DeleteAsync(int id);
    }
}
