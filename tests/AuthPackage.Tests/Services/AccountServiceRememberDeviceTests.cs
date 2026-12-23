using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class AccountServiceRememberDeviceTests : IDisposable
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<IPasswordHasher> _passHash = new();
    private readonly Mock<ITokenService<TestUser>> _tokenService = new();
    private readonly Mock<IPasswordHistoryRepository> _passwordHistoryRepo = new();
    private readonly AuthDbContext<TestUser> _context;
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;

    public AccountServiceRememberDeviceTests()
    {
        // Sqlite, not EF InMemory: RefreshTokenRepository bulk-revokes with ExecuteUpdateAsync,
        // which the InMemory provider cannot translate.
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseSqlite(_connection)
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private AccountService<TestUser> CreateService(bool deviceTrustEnabled)
    {
        var options = Options.Create(new AuthPackageOptions
        {
            DeviceTrust = new DeviceTrustOptions { Enabled = deviceTrustEnabled }
        });

        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            new Mock<IPasswordResetOtpRepository>().Object,
            _passwordHistoryRepo.Object,
            new Mock<IRoleRepository>().Object,
            new Mock<IAuditLogger>().Object,
            new Mock<IAuthEventHandler>().Object,
            new DefaultPermissionResolver(new Mock<IRoleRepository>().Object, new Mock<IPermissionRepository>().Object, options.Value.SuperAdmin),
            new Mock<ITokenGenerator>().Object,
            _passHash.Object,
            new DefaultLockoutPolicy(options.Value.Lockout),
            new UnitOfWork<TestUser, AuthDbContext<TestUser>>(_context, new Mock<ILogger<UnitOfWork<TestUser, AuthDbContext<TestUser>>>>().Object),
            options);

        return new AccountService<TestUser>(
            deps,
            _tokenService.Object,
            new Mock<IRegistrationPolicy<TestUser>>().Object,
            new Mock<IOneTimeTicketStore>().Object,
            new Mock<ILogger<AccountService<TestUser>>>().Object);
    }

    [Fact]
    public async Task LoginAsync_RememberDeviceTrue_AndFeatureEnabled_IssuesDeviceToken()
    {
        var service = CreateService(deviceTrustEnabled: true);
        var user = new TestUser { Id = Guid.NewGuid(), UserName = "u1", PasswordHash = "hash", IsActive = true };
        _userRepo.Setup(r => r.GetByIdentifierAsync("u1")).ReturnsAsync(user);
        _passHash.Setup(h => h.VerifyPassword("pw", "hash")).Returns(true);
        _tokenService.Setup(t => t.ProcessLoginAsync(user, It.IsAny<RequestMetadata>(), "Login"))
            .ReturnsAsync(new AuthResult { Success = true, AccessToken = "at" });
        _tokenService.Setup(t => t.IssueDeviceTrustTokenAsync(user, It.IsAny<RequestMetadata>()))
            .ReturnsAsync(new AuthResult { Success = true, DeviceToken = "device-token-1" });

        var result = await service.LoginAsync(new LoginRequest("u1", "pw", RememberDevice: true), new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.Equal("device-token-1", result.DeviceToken);
        _tokenService.Verify(t => t.IssueDeviceTrustTokenAsync(user, It.IsAny<RequestMetadata>()), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_RememberDeviceTrue_ButFeatureDisabled_DoesNotIssueDeviceToken()
    {
        var service = CreateService(deviceTrustEnabled: false);
        var user = new TestUser { Id = Guid.NewGuid(), UserName = "u2", PasswordHash = "hash", IsActive = true };
        _userRepo.Setup(r => r.GetByIdentifierAsync("u2")).ReturnsAsync(user);
        _passHash.Setup(h => h.VerifyPassword("pw", "hash")).Returns(true);
        _tokenService.Setup(t => t.ProcessLoginAsync(user, It.IsAny<RequestMetadata>(), "Login"))
            .ReturnsAsync(new AuthResult { Success = true, AccessToken = "at" });

        var result = await service.LoginAsync(new LoginRequest("u2", "pw", RememberDevice: true), new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.Null(result.DeviceToken);
        _tokenService.Verify(t => t.IssueDeviceTrustTokenAsync(It.IsAny<TestUser>(), It.IsAny<RequestMetadata>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_RememberDeviceFalse_DoesNotIssueDeviceToken()
    {
        var service = CreateService(deviceTrustEnabled: true);
        var user = new TestUser { Id = Guid.NewGuid(), UserName = "u3", PasswordHash = "hash", IsActive = true };
        _userRepo.Setup(r => r.GetByIdentifierAsync("u3")).ReturnsAsync(user);
        _passHash.Setup(h => h.VerifyPassword("pw", "hash")).Returns(true);
        _tokenService.Setup(t => t.ProcessLoginAsync(user, It.IsAny<RequestMetadata>(), "Login"))
            .ReturnsAsync(new AuthResult { Success = true, AccessToken = "at" });

        var result = await service.LoginAsync(new LoginRequest("u3", "pw"), new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.Null(result.DeviceToken);
        _tokenService.Verify(t => t.IssueDeviceTrustTokenAsync(It.IsAny<TestUser>(), It.IsAny<RequestMetadata>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordAsync_Success_RevokesAllDeviceTrustTokens()
    {
        var service = CreateService(deviceTrustEnabled: true);
        var user = new TestUser { Id = Guid.NewGuid(), PasswordHash = "old-hash" };
        _userRepo.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        _passHash.Setup(h => h.VerifyPassword("old", "old-hash")).Returns(true);
        _passHash.Setup(h => h.HashPassword("NewStrongPass123!")).Returns("new-hash");
        _passwordHistoryRepo.Setup(r => r.GetRecentByUserIdAsync(user.Id, It.IsAny<int>()))
            .ReturnsAsync(new List<PasswordHistory>());

        var result = await service.ChangePasswordAsync(user.Id, "old", "NewStrongPass123!", new RequestMetadata(null, null));

        Assert.True(result.Success);
        _tokenService.Verify(t => t.RevokeAllDeviceTrustTokensAsync(user.Id), Times.Once);
    }
}
