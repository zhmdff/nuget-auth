using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class BCryptPasswordHasher : IPasswordHasher
{
    private readonly PasswordOptions _options;

    public BCryptPasswordHasher(PasswordOptions options)
    {
        _options = options;
    }

    public string HashPassword(string password)
    {
        // BCrypt work factor (cost)
        var workFactor = _options.BcryptWorkFactor;
        if (workFactor < 4) workFactor = 4; // BCrypt min

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor);
    }

    public bool VerifyPassword(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }
}