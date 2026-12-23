using Xunit;
using Moq;
using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace Zhmdff.Auth.Tests.Services;

public class AccountServiceRegistrationTests
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<ITokenService<TestUser>> _tokenService = new();
    private readonly Mock<IAuthEventHandler> _events = new();
    private readonly AuthDbContext<TestUser> _context;

    public AccountServiceRegistrationTests()
    {
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);
    }

    private AccountService<TestUser> CreateService(bool issueTokenOnRegistration = true)
    {
        var options = Options.Create(new AuthPackageOptions
        {
            Password = new PasswordOptions { MinLength = 6 },
            Register = new RegisterOptions { AllowAnonymous = true, IssueTokenOnRegistration = issueTokenOnRegistration }
        });

        var passHistoryRepo = new Mock<IPasswordHistoryRepository>();
        passHistoryRepo.Setup(r => r.GetRecentByUserIdAsync(It.IsAny<Guid>(), It.IsAny<int>()))
            .ReturnsAsync(new List<PasswordHistory>());

        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            new Mock<IPasswordResetOtpRepository>().Object,
            passHistoryRepo.Object,
            new Mock<IRoleRepository>().Object,
            new Mock<IAuditLogger>().Object,
            _events.Object,
            new DefaultPermissionResolver(
                new Mock<IRoleRepository>().Object,
                new Mock<IPermissionRepository>().Object,
                options.Value.SuperAdmin),
            new Mock<ITokenGenerator>().Object,
            new Mock<IPasswordHasher>().Object,
            new Mock<ILockoutPolicy>().Object,
            new UnitOfWork<TestUser, AuthDbContext<TestUser>>(
                _context,
                new Mock<ILogger<UnitOfWork<TestUser, AuthDbContext<TestUser>>>>().Object),
            options);

        var permissionResolver = new DefaultPermissionResolver(
            new Mock<IRoleRepository>().Object,
            new Mock<IPermissionRepository>().Object,
            options.Value.SuperAdmin);

        return new AccountService<TestUser>(
            deps,
            _tokenService.Object,
            new DefaultRegistrationPolicy<TestUser>(options.Value.Register, options, permissionResolver),
            new Mock<IOneTimeTicketStore>().Object,
            new Mock<ILogger<AccountService<TestUser>>>().Object);
    }

    [Fact]
    public async Task RegisterAsync_IssueTokenTrue_ReturnsAccessToken()
    {
        var service = CreateService(issueTokenOnRegistration: true);
        _userRepo.Setup(r => r.GetByIdentifierAsync(It.IsAny<string>())).ReturnsAsync((TestUser?)null);
        _userRepo.Setup(r => r.CreateAsync(It.IsAny<TestUser>())).ReturnsAsync(new TestUser());
        _events.Setup(e => e.OnUserCreatedAsync(It.IsAny<TestUser>())).Returns(Task.CompletedTask);

        _tokenService.Setup(t => t.ProcessLoginAsync(It.IsAny<TestUser>(), It.IsAny<RequestMetadata>(), "Registration"))
            .ReturnsAsync(new AuthResult { Success = true, AccessToken = "token123" });

        var result = await service.RegisterAsync(
            new RegisterRequest("new@example.com", "Password1"),
            new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.Equal("token123", result.AccessToken);
    }

    [Fact]
    public async Task RegisterAsync_DatabaseError_DoesNotShowDetails()
    {
        var service = CreateService();
        _userRepo.Setup(r => r.CreateAsync(It.IsAny<TestUser>())).ThrowsAsync(new InvalidOperationException("secret table name"));

        var result = await service.RegisterAsync(new RegisterRequest("new@example.com", "Password1"), new RequestMetadata(null, null));

        Assert.False(result.Success);
        Assert.Equal("Registration failed", result.ErrorMessage);
    }

    [Fact]
    public async Task RegisterAsync_IssueTokenFalse_ReturnsNoToken()
    {
        var service = CreateService(issueTokenOnRegistration: false);
        _userRepo.Setup(r => r.GetByIdentifierAsync(It.IsAny<string>())).ReturnsAsync((TestUser?)null);
        _userRepo.Setup(r => r.CreateAsync(It.IsAny<TestUser>())).ReturnsAsync(new TestUser());
        _events.Setup(e => e.OnUserCreatedAsync(It.IsAny<TestUser>())).Returns(Task.CompletedTask);

        var result = await service.RegisterAsync(
            new RegisterRequest("new@example.com", "Password1"),
            new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.Null(result.AccessToken);
        _tokenService.Verify(t => t.ProcessLoginAsync(It.IsAny<TestUser>(), It.IsAny<RequestMetadata>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ReturnsError()
    {
        var service = CreateService();
        _userRepo.Setup(r => r.GetByIdentifierAsync("exists@example.com"))
            .ReturnsAsync(new TestUser { Email = "exists@example.com" });

        var result = await service.RegisterAsync(
            new RegisterRequest("exists@example.com", "Password1"),
            new RequestMetadata(null, null));

        Assert.False(result.Success);
        Assert.Contains("already exists", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
