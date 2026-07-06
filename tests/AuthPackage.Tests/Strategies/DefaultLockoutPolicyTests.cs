using Zhmdff.Auth;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Zhmdff.Auth.Tests.Strategies;

public class DefaultLockoutPolicyTests
{
    private static DefaultLockoutPolicy CreatePolicy(int maxAttempts = 5, int lockoutMinutes = 15, bool progressiveBackoff = true)
    {
        var options = new LockoutOptions
        {
            MaxFailedAttempts = maxAttempts,
            LockoutMinutes = lockoutMinutes,
            EnableProgressiveBackoff = progressiveBackoff
        };
        return new DefaultLockoutPolicy(options);
    }

    private static ZhmdffAuthUser CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        FailedLoginAttempts = 0,
        LockoutEnd = null
    };

    [Fact]
    public void IsLockedOut_NoLockout_ReturnsFalse()
    {
        var policy = CreatePolicy();
        var user = CreateUser();

        Assert.False(policy.IsLockedOut(user));
    }

    [Fact]
    public void IsLockedOut_LockoutExpired_ReturnsFalse()
    {
        var policy = CreatePolicy();
        var user = CreateUser();
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(-1);

        Assert.False(policy.IsLockedOut(user));
    }

    [Fact]
    public void IsLockedOut_LockoutActive_ReturnsTrue()
    {
        var policy = CreatePolicy();
        var user = CreateUser();
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10);

        Assert.True(policy.IsLockedOut(user));
    }

    [Fact]
    public void RecordFailedAttempt_IncrementsCounter()
    {
        var policy = CreatePolicy();
        var user = CreateUser();

        policy.RecordFailedAttempt(user);

        Assert.Equal(1, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEnd);
    }

    [Fact]
    public void RecordFailedAttempt_ReachesMax_LocksAccount()
    {
        // Flat lockout: progressive backoff disabled so MaxFailedAttempts governs
        var policy = CreatePolicy(maxAttempts: 3, lockoutMinutes: 15, progressiveBackoff: false);
        var user = CreateUser();

        policy.RecordFailedAttempt(user);
        policy.RecordFailedAttempt(user);
        policy.RecordFailedAttempt(user);

        Assert.Equal(3, user.FailedLoginAttempts);
        Assert.NotNull(user.LockoutEnd);
        Assert.True(user.LockoutEnd > DateTime.UtcNow);
    }

    [Fact]
    public void ResetAttempts_ClearsCounterAndLockout()
    {
        var policy = CreatePolicy();
        var user = CreateUser();
        user.FailedLoginAttempts = 4;
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10);

        policy.ResetAttempts(user);

        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEnd);
    }

    [Fact]
    public void GetLockoutDuration_5Attempts_Returns1Minute()
    {
        var policy = CreatePolicy();
        Assert.Equal(TimeSpan.FromMinutes(1), policy.GetLockoutDuration(5));
    }

    [Fact]
    public void GetLockoutDuration_10Attempts_Returns15Minutes()
    {
        var policy = CreatePolicy();
        Assert.Equal(TimeSpan.FromMinutes(15), policy.GetLockoutDuration(10));
    }

    [Fact]
    public void GetLockoutDuration_20Attempts_Returns60Minutes()
    {
        var policy = CreatePolicy();
        Assert.Equal(TimeSpan.FromMinutes(60), policy.GetLockoutDuration(20));
    }

    [Fact]
    public void RecordFailedAttempt_Progressive_5thAttemptLocksFor1Min()
    {
        var options = new LockoutOptions { EnableProgressiveBackoff = true };
        var policy = new DefaultLockoutPolicy(options);
        var user = new ZhmdffAuthUser { FailedLoginAttempts = 4 };

        policy.RecordFailedAttempt(user);

        Assert.NotNull(user.LockoutEnd);
        var remaining = user.LockoutEnd!.Value - DateTime.UtcNow;
        Assert.True(remaining.TotalSeconds > 50 && remaining.TotalSeconds <= 65);
    }

    [Fact]
    public void RecordFailedAttempt_ProgressiveDisabled_UsesFlat()
    {
        var options = new LockoutOptions { EnableProgressiveBackoff = false, MaxFailedAttempts = 3, LockoutMinutes = 20 };
        var policy = new DefaultLockoutPolicy(options);
        var user = new ZhmdffAuthUser { FailedLoginAttempts = 2 };

        policy.RecordFailedAttempt(user);

        Assert.NotNull(user.LockoutEnd);
        var remaining = user.LockoutEnd!.Value - DateTime.UtcNow;
        Assert.True(remaining.TotalMinutes > 19 && remaining.TotalMinutes <= 21);
    }
}
