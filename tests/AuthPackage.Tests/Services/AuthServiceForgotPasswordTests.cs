using AuthPackage.Core.DTOs;
using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace AuthPackage.Tests.Services;

public class AuthServiceForgotPasswordTests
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

    public AuthServiceForgotPasswordTests()
    {
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);

        _options = Options.Create(new AuthPackageOptions
        {
            PasswordReset = new PasswordResetOptions
            {
                OtpExpiryMinutes = 10,
                MailgunDomain = "test.com",
                MailgunApiKey = "key"
            }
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
    public async Task ForgotPasswordAsync_UserExists_GeneratesOtpAndSendsEmail()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com", IsActive = true };
        _userRepo.Setup(r => r.GetByIdentifierAsync("test@example.com")).ReturnsAsync(user);

        var request = new ForgotPasswordRequest("test@example.com");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ForgotPasswordAsync(request, meta);

        // Assert
        Assert.True(result.Success);
        _otpRepo.Verify(r => r.InvalidateAllForUserAsync(user.Id), Times.Once);
        _otpRepo.Verify(r => r.CreateAsync(It.Is<PasswordResetOtp>(o => o.UserId == user.Id)), Times.Once);
        _mail.Verify(m => m.SendAsync(user.Email, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        _audit.Verify(a => a.LogAsync("ForgotPassword", true, "User", user.Id.ToString(), null, user.Id, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_UserNotFound_ReturnsSuccessSilently()
    {
        // Arrange
        var service = CreateService();
        _userRepo.Setup(r => r.GetByIdentifierAsync("missing@example.com")).ReturnsAsync((TestUser)null);

        var request = new ForgotPasswordRequest("missing@example.com");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ForgotPasswordAsync(request, meta);

        // Assert
        Assert.True(result.Success);
        _otpRepo.Verify(r => r.CreateAsync(It.IsAny<PasswordResetOtp>()), Times.Never);
        _mail.Verify(m => m.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ForgotPasswordAsync_UserInactive_ReturnsSuccessSilently()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "inactive@example.com", IsActive = false };
        _userRepo.Setup(r => r.GetByIdentifierAsync("inactive@example.com")).ReturnsAsync(user);

        var request = new ForgotPasswordRequest("inactive@example.com");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ForgotPasswordAsync(request, meta);

        // Assert
        Assert.True(result.Success);
        _otpRepo.Verify(r => r.CreateAsync(It.IsAny<PasswordResetOtp>()), Times.Never);
        _mail.Verify(m => m.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
