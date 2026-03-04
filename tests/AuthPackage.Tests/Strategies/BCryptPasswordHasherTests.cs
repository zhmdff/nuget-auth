using Xunit;
using AuthPackage.Infrastructure.Strategies;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Options;
using Moq;

namespace AuthPackage.Tests.Strategies;

public class BCryptPasswordHasherTests
{
    private readonly BCryptPasswordHasher _hasher;

    public BCryptPasswordHasherTests()
    {
        var options = new AuthPackageOptions();
        var mockOptions = new Mock<IOptions<AuthPackageOptions>>();
        mockOptions.Setup(o => o.Value).Returns(options);
        _hasher = new BCryptPasswordHasher(mockOptions.Object);
    }

    [Fact]
    public void HashPassword_ReturnsNonEmptyHash()
    {
        var hash = _hasher.HashPassword("TestPassword123");

        Assert.False(string.IsNullOrEmpty(hash));
        Assert.NotEqual("TestPassword123", hash);
    }

    [Fact]
    public void HashPassword_DifferentCallsProduceDifferentHashes()
    {
        var hash1 = _hasher.HashPassword("SamePassword");
        var hash2 = _hasher.HashPassword("SamePassword");

        Assert.NotEqual(hash1, hash2); // BCrypt salts differ
    }

    [Fact]
    public void VerifyPassword_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.HashPassword("MyPassword!");

        Assert.True(_hasher.VerifyPassword("MyPassword!", hash));
    }

    [Fact]
    public void VerifyPassword_WrongPassword_ReturnsFalse()
    {
        var hash = _hasher.HashPassword("MyPassword!");

        Assert.False(_hasher.VerifyPassword("WrongPassword!", hash));
    }

    [Fact]
    public void VerifyPassword_InvalidHash_ReturnsFalse()
    {
        Assert.False(_hasher.VerifyPassword("password", "not-a-valid-hash"));
    }
}
