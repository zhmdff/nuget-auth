using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Microsoft.Extensions.Caching.Memory;

namespace Zhmdff.Auth.Tests.Services;

public class AuthServiceForgotPasswordTests
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<IPasswordResetOtpRepository> _otpRepo = new();
    private readonly Mock<IPasswordHasher> _passHash = new();
    private readonly Mock<IAuthEventHandler> _events = new();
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
                Enabled = true,
                OtpExpiryMinutes = 10
            }
        });
    }

    private ResetService<TestUser> CreateService()
    {
        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            _otpRepo.Object,
            new Mock<IPasswordHistoryRepository>().Object,
            new Mock<IRoleRepository>().Object,
            new Mock<IAuditLogger>().Object,
            _events.Object,
            new DefaultPermissionResolver(new Mock<IRoleRepository>().Object, new Mock<IPermissionRepository>().Object, _options.Value.SuperAdmin),
            new Mock<ITokenGenerator>().Object,
            _passHash.Object,
            new Mock<ILockoutPolicy>().Object,
            new UnitOfWork<TestUser, AuthDbContext<TestUser>>(_context, new Mock<ILogger<UnitOfWork<TestUser, AuthDbContext<TestUser>>>>().Object),
            _options);

        return new ResetService<TestUser>(
            deps,
            new[] { _mail.Object },
            new Mock<ILogger<ResetService<TestUser>>>().Object,
            new Mock<ITokenService<TestUser>>().Object,
            new DefaultAuthEmailTemplates());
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
        _otpRepo.Verify(r => r.InvalidateAllForUserAsync(user.Id, OtpPurpose.PasswordReset), Times.Once);
        _otpRepo.Verify(r => r.CreateAsync(It.Is<PasswordResetOtp>(o => o.UserId == user.Id)), Times.Once);
        _mail.Verify(m => m.SendAsync(user.Email, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_UserNotFound_ReturnsSuccessSilently()
    {
        // Arrange
        var service = CreateService();
        _userRepo.Setup(r => r.GetByIdentifierAsync("missing@example.com")).ReturnsAsync((TestUser?)null);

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
