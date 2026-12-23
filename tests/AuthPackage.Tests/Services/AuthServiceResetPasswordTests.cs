using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using Microsoft.Extensions.Caching.Memory;
using System.IO;

namespace Zhmdff.Auth.Tests.Services;

public class AuthServiceResetPasswordTests : IDisposable
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly Mock<IPasswordHasher> _passHash = new();
    private readonly Mock<IAuthEventHandler> _events = new();
    private readonly Mock<ITokenService<TestUser>> _tokenService = new();
    private readonly AuthDbContext<TestUser> _context;
    private readonly IOptions<AuthPackageOptions> _options;
    private readonly string _dbPath;

    public AuthServiceResetPasswordTests()
    {
        // Use SQLite instead of InMemory since ExecuteUpdateAsync is not supported by InMemory provider
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);
        _context.Database.EnsureCreated();

        _options = Options.Create(new AuthPackageOptions
        {
            Password = new PasswordOptions { MinLength = 8 },
            PasswordReset = new PasswordResetOptions { Enabled = true, OtpExpiryMinutes = 10, MaxOtpVerifyAttempts = 5 }
        });
    }

    public void Dispose()
    {
        _context.Dispose();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
    }

    private async Task AddOtpAsync(PasswordResetOtp otp)
    {
        _context.PasswordResetOtps.Add(otp);
        await _context.SaveChangesAsync();
    }

    private ResetService<TestUser> CreateService()
    {
        var passHistoryRepo = new Mock<IPasswordHistoryRepository>();
        passHistoryRepo.Setup(r => r.GetRecentByUserIdAsync(It.IsAny<Guid>(), It.IsAny<int>())).ReturnsAsync(new List<PasswordHistory>());

        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            new PasswordResetOtpRepository<TestUser>(_context),
            passHistoryRepo.Object,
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
            Enumerable.Empty<IMailSender>(),
            new Mock<ILogger<ResetService<TestUser>>>().Object,
            _tokenService.Object,
            new DefaultAuthEmailTemplates());
    }

    [Fact]
    public async Task ResetPasswordAsync_ValidOtp_UpdatesPasswordAndRevokesTokens()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com", PasswordHash = "old" };
        var rawOtp = "123456";
        var otpHash = OtpHelper.HashOtp(rawOtp, user.Id.ToString());
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = otpHash, ExpiresAt = DateTime.UtcNow.AddMinutes(10) };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        await AddOtpAsync(otp);
        _passHash.Setup(h => h.HashPassword("NewStrongPass123!")).Returns("new_hash");
        _passHash.Setup(h => h.VerifyPassword("NewStrongPass123!", It.IsAny<string>())).Returns(false);

        // Add user to database first (foreign key requirement)
        _context.Set<TestUser>().Add(user);
        await _context.SaveChangesAsync();

        // Add some existing tokens to the database to verify revocation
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

        // ExecuteUpdateAsync bypasses change tracking, so refresh context to see updated values
        _context.ChangeTracker.Clear();
        var revokedToken = await _context.Set<RefreshToken>().FirstAsync();
        Assert.True(revokedToken.IsRevoked);
        Assert.Equal("PASSWORD_RESET", revokedToken.ReplacedByToken);

        _userRepo.Verify(r => r.UpdateAsync(user), Times.Once);
        _events.Verify(e => e.OnPasswordChangedAsync(user), Times.Once);
        _tokenService.Verify(t => t.RevokeAllDeviceTrustTokensAsync(user.Id), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_WrongOtp_ReturnsError()
    {
        // Arrange
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com" };
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = "different_hash", ExpiresAt = DateTime.UtcNow.AddMinutes(10) };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        await AddOtpAsync(otp);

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
        var otpHash = OtpHelper.HashOtp(rawOtp, user.Id.ToString());
        var otp = new PasswordResetOtp { UserId = user.Id, OtpHash = otpHash, ExpiresAt = DateTime.UtcNow.AddMinutes(10) };

        _userRepo.Setup(r => r.GetByIdentifierAsync(user.Email)).ReturnsAsync(user);
        await AddOtpAsync(otp);

        var request = new ResetPasswordRequest(user.Email, rawOtp, "weak");
        var meta = new RequestMetadata("127.0.0.1", "test");

        // Act
        var result = await service.ResetPasswordAsync(request, meta);

        // Assert
        Assert.False(result.Success);
        Assert.Contains("at least", result.ErrorMessage?.ToLower());
    }

    [Fact]
    public async Task VerifyResetCode_ExceedsMaxAttempts_InvalidatesOtp()
    {
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com", IsActive = true };
        var otpEntry = new PasswordResetOtp
        {
            UserId = user.Id,
            OtpHash = OtpHelper.HashOtp("999999", user.Id.ToString()),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            AttemptCount = 0
        };

        _userRepo.Setup(r => r.GetByIdentifierAsync("test@example.com")).ReturnsAsync(user);
        await AddOtpAsync(otpEntry);

        // 5 bad guesses
        for (int i = 0; i < 5; i++)
        {
            await service.VerifyResetCodeAsync(
                new VerifyResetCodeRequest("test@example.com", "000000"),
                new RequestMetadata(null, null));
        }

        // The counter changes in the database only
        await _context.Entry(otpEntry).ReloadAsync();
        Assert.Equal(5, otpEntry.AttemptCount);

        var result = await service.VerifyResetCodeAsync(
            new VerifyResetCodeRequest("test@example.com", "999999"),
            new RequestMetadata(null, null));
        Assert.False(result.Success);
    }

    [Fact]
    public async Task VerifyResetCode_CorrectOtpWithinAttemptLimit_Succeeds()
    {
        var service = CreateService();
        var user = new TestUser { Id = Guid.NewGuid(), Email = "test@example.com", IsActive = true };
        var rawOtp = "654321";
        var otpEntry = new PasswordResetOtp
        {
            UserId = user.Id,
            OtpHash = OtpHelper.HashOtp(rawOtp, user.Id.ToString()),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            AttemptCount = 2 // 2 prior failures, still under limit of 5
        };

        _userRepo.Setup(r => r.GetByIdentifierAsync("test@example.com")).ReturnsAsync(user);
        await AddOtpAsync(otpEntry);

        var result = await service.VerifyResetCodeAsync(
            new VerifyResetCodeRequest("test@example.com", rawOtp),
            new RequestMetadata(null, null));

        Assert.True(result.Success);
        Assert.False(otpEntry.IsUsed);
    }
}
