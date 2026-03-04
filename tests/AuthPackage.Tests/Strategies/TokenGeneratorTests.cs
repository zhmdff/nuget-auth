using Xunit;
using AuthPackage.Infrastructure.Strategies;
using AuthPackage.Core.Options;
using AuthPackage.Core.Entities;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;

namespace AuthPackage.Tests.Strategies;

public class TokenGeneratorTests
{
    private readonly Mock<IOptions<AuthPackageOptions>> _mockOptions;
    private readonly AuthPackageOptions _options;

    public TokenGeneratorTests()
    {
        _options = new AuthPackageOptions();
        _mockOptions = new Mock<IOptions<AuthPackageOptions>>();
        _mockOptions.Setup(o => o.Value).Returns(_options);
    }

    [Fact]
    public void GenerateAccessToken_ShortSecret_ThrowsInvalidOperationException()
    {
        _options.Jwt.SecretKey = "too-short";
        var generator = new TokenGenerator(_mockOptions.Object);
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "test@example.com" };

        var ex = Assert.Throws<InvalidOperationException>(() => 
            generator.GenerateAccessToken(user, new[] { "User" }, Enumerable.Empty<string>()));
        
        Assert.Contains("at least 32 characters", ex.Message);
    }

    [Fact]
    public void GenerateAccessToken_ValidSecret_GeneratesToken()
    {
        // 32 characters exactly
        _options.Jwt.SecretKey = "12345678901234567890123456789012";
        _options.Jwt.Issuer = "test";
        _options.Jwt.Audience = "test";
        
        var generator = new TokenGenerator(_mockOptions.Object);
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "test@example.com" };

        var token = generator.GenerateAccessToken(user, new[] { "User" }, Enumerable.Empty<string>());
        
        Assert.False(string.IsNullOrEmpty(token));
    }
}
