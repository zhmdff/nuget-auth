using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace AuthPackage.Tests.Services;

public class AuthServiceResetPasswordTests
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<IRefreshTokenRepository> _tokenRepo = new();
    private readonly Mock<IRoleRepository> _roleRepo = new();
    private readonly Mock<IPermissionRepository> _permRepo = new();
    private readonly Mock<ITokenGenerator> _tokenGen = new();
    private readonly Mock<IPasswordHasher> _passHash = new();
    private readonly Mock<ILockoutPolicy> _lockout = new();
    private readonly Mock<IAuditLogger> _audit = new();
    private readonly Mock<IAuthEventHandler> _events = new();
    private readonly Mock<IPermissionResolver> _permResolver = new();
    private readonly Mock<IUserClaimsEnricher> _enricher = new();
    private readonly Mock<IPasswordResetOtpRepository> _otpRepo = new();
    private readonly Mock<IMailSender> _mail = new();
    private readonly AuthDbContext<TestUser> _context;
    private readonly IOptions<AuthPackageOptions> _options;

    public AuthServiceResetPasswordTests()
    {
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(x => x.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);

        _options = Options.Create(new AuthPackageOptions
        {
            Password = new PasswordOptions { MinLength = 8 },
            PasswordReset = new PasswordResetOptions { OtpExpiryMinutes = 10 }
        });
    }

    private AuthService<TestUser> CreateService()
    {
        return new AuthService<TestUser>(
            _userRepo.Object,
            _tokenRepo.Object,
            _roleRepo.Object,
            _permRepo.Object,
            _tokenGen.Object,
            _passHash.Object,
            _lockout.Object,
            _audit.Object,
            _events.Object,
            _permResolver.Object,
            _enricher.Object,
            _otpRepo.Object,
            _mail.Object,
            _context,
            _options);
    }

    [Fact]
    public async Task ResetPasswordAsync_ValidOtp_UpdatesPasswordAndRevokesTokens()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com", PasswordHash = "old" };
        var rawOtp = "123456";
        var otpHash = AuthService<TestUser>.HashOtp(rawOtp, user.Id.ToString());
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = otpHash };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        _otpRepo.Setup(r => r.GetLatestValidByUserIdAsync(user.Id)).ReturnsAsync(otp);
        _passHash.Setup(h => h.HashPassword("NewStrongPass123!")).Returns("new_hash");

        // Add some existing tokens to the in-memory DB to verify revocation
        _context.Set<RefreshToken>().Add(new RefreshToken { UserId = user.Id, TokenHash = "t1", IsRevoked = false });
        await _context.SaveChangesAsync();

        var request = new ResetPasswordRequest(user.Email, rawOtp, "NewStrongPass123!");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ResetPasswordAsync(request, meta);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("new_hash", user.PasswordHash);
        Assert.True(otp.IsUsed);
        
        var revokedToken = await _context.Set<RefreshToken>().FirstAsync();
        Assert.True(revokedToken.IsRevoked);
        Assert.Equal("PASSWORD_RESET", revokedToken.ReplacedByToken);

        _userRepo.Verify(r => r.UpdateAsync(user), Times.Once);
        _events.Verify(e => e.OnPasswordChangedAsync(user), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_WrongOtp_ReturnsError()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com" };
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = "different_hash" };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        _otpRepo.Setup(r => r.GetLatestValidByUserIdAsync(user.Id)).ReturnsAsync(otp);

        var request = new ResetPasswordRequest(user.Email, "111111", "NewPass123!");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ResetPasswordAsync(request, meta);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("invalid", result.ErrorMessage?.ToLower());
        _passHash.Verify(h => h.HashPassword(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_WeakPassword_ReturnsError()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com" };
        var rawOtp = "123456";
        var otpHash = AuthService<TestUser>.HashOtp(rawOtp, user.Id.ToString());
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = otpHash };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        _otpRepo.Setup(r => r.GetLatestValidByUserIdAsync(user.Id)).ReturnsAsync(otp);

        var request = new ResetPasswordRequest(user.Email, rawOtp, "weak");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ResetPasswordAsync(request, meta);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("at least", result.ErrorMessage?.ToLower());
    }
}
