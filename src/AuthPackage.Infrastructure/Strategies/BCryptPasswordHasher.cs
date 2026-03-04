using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Options;

namespace AuthPackage.Infrastructure.Strategies;

public class BCryptPasswordHasher : IPasswordHasher
{
    private readonly AuthPackageOptions _options;

    public BCryptPasswordHasher(IOptions<AuthPackageOptions> options)
    {
        _options = options.Value;
    }

    public string HashPassword(string password)
    {
        // BCrypt work factor (cost)
        var workFactor = _options.Password.BcryptWorkFactor;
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
