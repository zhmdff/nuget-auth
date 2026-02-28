using Xunit;
using AuthPackage.Core.Entities;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Strategies;
using Microsoft.Extensions.Options;
using Moq;

namespace AuthPackage.Tests.Strategies;

public class DefaultLockoutPolicyTests
{
    private static DefaultLockoutPolicy CreatePolicy(int maxAttempts = 5, int lockoutMinutes = 15)
    {
        var options = new AuthPackageOptions
        {
            Lockout = new LockoutOptions
            {
                MaxFailedAttempts = maxAttempts,
                LockoutMinutes = lockoutMinutes
            }
        };
        var mock = new Mock<IOptions<AuthPackageOptions>>();
        mock.Setup(o => o.Value).Returns(options);
        return new DefaultLockoutPolicy(mock.Object);
    }

    private static ApplicationUser CreateUser() => new()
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
        var policy = CreatePolicy(maxAttempts: 3, lockoutMinutes: 15);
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
}
