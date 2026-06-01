using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class DefaultLockoutPolicy : ILockoutPolicy
{
    private readonly LockoutOptions _options;

    public DefaultLockoutPolicy(LockoutOptions options)
    {
        _options = options;
    }

    public bool IsLockedOut(BaseAuthUser user)
    {
        if (user.LockoutEnd == null) return false;
        return user.LockoutEnd > DateTime.UtcNow;
    }

    public void RecordFailedAttempt(BaseAuthUser user)
    {
        user.FailedLoginAttempts++;

        if (_options.EnableProgressiveBackoff)
        {
            var duration = GetLockoutDuration(user.FailedLoginAttempts);
            if (duration > TimeSpan.Zero)
                user.LockoutEnd = DateTime.UtcNow.Add(duration);
        }
        else if (user.FailedLoginAttempts >= _options.MaxFailedAttempts)
        {
            user.LockoutEnd = DateTime.UtcNow.AddMinutes(_options.LockoutMinutes);
        }
    }

    public void ResetAttempts(BaseAuthUser user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
    }

    public TimeSpan GetLockoutDuration(int failedAttemptCount)
    {
        if (!_options.EnableProgressiveBackoff)
            return TimeSpan.FromMinutes(_options.LockoutMinutes);

        var step = _options.ProgressiveSteps
            .Where(s => failedAttemptCount >= s.FailedAttempts)
            .OrderByDescending(s => s.FailedAttempts)
            .FirstOrDefault();

        return step != null ? TimeSpan.FromMinutes(step.LockoutMinutes) : TimeSpan.Zero;
    }
}