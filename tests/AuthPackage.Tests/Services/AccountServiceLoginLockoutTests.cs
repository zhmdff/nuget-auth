using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class AccountServiceLoginLockoutTests
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<IPasswordHasher> _passHash = new();
    private readonly Mock<IAuthEventHandler> _events = new();
    private readonly Mock<IAuditLogger> _auditLogger = new();
    private readonly AuthDbContext<TestUser> _context;
    private readonly DefaultLockoutPolicy _lockoutPolicy;

    public AccountServiceLoginLockoutTests()
    {
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);

        _lockoutPolicy = new DefaultLockoutPolicy(new LockoutOptions
        {
            EnableProgressiveBackoff = false,
            MaxFailedAttempts = 3,
            LockoutMinutes = 15,
        });
    }

    private AccountService<TestUser> CreateService()
    {
        var options = Options.Create(new AuthPackageOptions());
        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            new Mock<IPasswordResetOtpRepository>().Object,
            new Mock<IPasswordHistoryRepository>().Object,
            new Mock<IRoleRepository>().Object,
            _auditLogger.Object,
            _events.Object,
            new DefaultPermissionResolver(
                new Mock<IRoleRepository>().Object,
                new Mock<IPermissionRepository>().Object,
                options.Value.SuperAdmin),
            new Mock<ITokenGenerator>().Object,
            _passHash.Object,
            _lockoutPolicy,
            new UnitOfWork<TestUser, AuthDbContext<TestUser>>(
                _context,
                new Mock<ILogger<UnitOfWork<TestUser, AuthDbContext<TestUser>>>>().Object),
            options);

        var tokenService = new Mock<ITokenService<TestUser>>();
        var registrationPolicy = new Mock<IRegistrationPolicy<TestUser>>();

        return new AccountService<TestUser>(
            deps,
            tokenService.Object,
            registrationPolicy.Object,
            new Mock<IOneTimeTicketStore>().Object,
            new Mock<ILogger<AccountService<TestUser>>>().Object);
    }

    [Fact]
    public async Task LoginAsync_WrongPassword_TriggersLockout_ReturnsLockoutMessage()
    {
        var service = CreateService();
        var user = new TestUser
        {
            Id = Guid.NewGuid(),
            UserName = "locked-user",
            NormalizedUserName = "LOCKED-USER",
            PasswordHash = "hash",
            IsActive = true,
            FailedLoginAttempts = 2,
        };

        _userRepo.Setup(r => r.GetByIdentifierAsync("locked-user")).ReturnsAsync(user);
        _passHash.Setup(h => h.VerifyPassword("wrong", "hash")).Returns(false);

        var result = await service.LoginAsync(
            new LoginRequest("locked-user", "wrong"),
            new RequestMetadata("127.0.0.1", "test-agent"));

        Assert.False(result.Success);
        Assert.Equal("Account is temporarily locked", result.ErrorMessage);
        Assert.NotNull(result.LockoutEnd);
        Assert.True(result.LockoutEnd > DateTime.UtcNow);
    }
}
