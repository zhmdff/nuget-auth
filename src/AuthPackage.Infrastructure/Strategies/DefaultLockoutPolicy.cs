using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Options;

namespace AuthPackage.Infrastructure.Strategies;

public class DefaultLockoutPolicy : ILockoutPolicy
{
    private readonly AuthPackageOptions _options;

    public DefaultLockoutPolicy(IOptions<AuthPackageOptions> options)
    {
        _options = options.Value;
    }

    public bool IsLockedOut(BaseAuthUser user)
    {
        if (user.LockoutEnd == null) return false;
        if (user.LockoutEnd <= DateTime.UtcNow)
        {
            // Lockout expired
            return false;
        }
        return true;
    }

    public void RecordFailedAttempt(BaseAuthUser user)
    {
        user.FailedLoginAttempts++;
        if (user.FailedLoginAttempts >= _options.Lockout.MaxFailedAttempts)
        {
            user.LockoutEnd = DateTime.UtcNow.AddMinutes(_options.Lockout.LockoutMinutes);
        }
    }

    public void ResetAttempts(BaseAuthUser user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
    }
}
