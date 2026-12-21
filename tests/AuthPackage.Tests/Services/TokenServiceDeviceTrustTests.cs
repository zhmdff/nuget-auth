using Zhmdff.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Distributed;
using Moq;
using Xunit;
using System.IO;

namespace Zhmdff.Auth.Tests.Services;

public class TokenServiceDeviceTrustTests : IDisposable
{
    private readonly Mock<IUserRepository<TestUser>> _userRepo = new();
    private readonly AuthDbContext<TestUser> _context;
    private readonly string _dbPath;
    private readonly IOptions<AuthPackageOptions> _options;

    public TokenServiceDeviceTrustTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        var dbOptions = new DbContextOptionsBuilder<AuthDbContext<TestUser>>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _context = new AuthDbContext<TestUser>(dbOptions);
        _context.Database.EnsureCreated();

        _options = Options.Create(new AuthPackageOptions
        {
            // TokenGenerator's constructor guard requires >=32 chars; TokenService construction
            // is real (not mocked) per the plan, so this must be set for ProcessLoginAsync to succeed.
            Jwt = new JwtOptions { SecretKey = "12345678901234567890123456789012" },
            DeviceTrust = new DeviceTrustOptions { Enabled = true, ExpiryDays = 90 }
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

    private TokenService<TestUser> CreateService()
    {
        // ProcessLoginAsync (exercised via RedeemDeviceTrustTokenAsync) resolves roles/permissions
        // through DefaultPermissionResolver, which dereferences the role/permission repo results
        // directly (no null-guard) — an unconfigured loose Mock returns null here and NREs, so both
        // repos must be stubbed to return empty collections.
        var roleRepoForResolver = new Mock<IRoleRepository>();
        roleRepoForResolver.Setup(r => r.GetRoleNamesByUserIdAsync(It.IsAny<Guid>())).ReturnsAsync(new List<string>());
        var permissionRepoForResolver = new Mock<IPermissionRepository>();
        permissionRepoForResolver.Setup(r => r.GetByUserIdAsync(It.IsAny<Guid>())).ReturnsAsync(new List<Permission>());

        var deps = new AuthServiceDependencies<TestUser>(
            _userRepo.Object,
            new RefreshTokenRepository<TestUser>(_context),
            new Mock<IPasswordResetOtpRepository>().Object,
            new Mock<IPasswordHistoryRepository>().Object,
            new Mock<IRoleRepository>().Object,
            new Mock<IAuditLogger>().Object,
            new Mock<IAuthEventHandler>().Object,
            new DefaultPermissionResolver(roleRepoForResolver.Object, permissionRepoForResolver.Object, _options.Value.SuperAdmin),
            new TokenGenerator(_options.Value.Jwt, _options.Value.Role, _options, new DefaultClaimsTransformer()),
            new Mock<IPasswordHasher>().Object,
            new Mock<ILockoutPolicy>().Object,
            new UnitOfWork<TestUser, AuthDbContext<TestUser>>(_context, new Mock<ILogger<UnitOfWork<TestUser, AuthDbContext<TestUser>>>>().Object),
            _options);

        return new TokenService<TestUser>(
            deps,
            new DefaultUserClaimsEnricher(),
            new Mock<IDistributedCache>().Object,
            new Mock<ILogger<TokenService<TestUser>>>().Object,
            new DeviceTrustTokenRepository<TestUser>(_context));
    }

    private async Task<TestUser> CreateUserAsync()
    {
        var user = new TestUser { Id = Guid.NewGuid(), Email = "dt@test.com", UserName = "dt", IsActive = true };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        _userRepo.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        return user;
    }

    [Fact]
    public async Task IssueDeviceTrustTokenAsync_ReturnsRawTokenAndPersistsHash()
    {
        var service = CreateService();
        var user = await CreateUserAsync();

        var result = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata("127.0.0.1", "test-agent"));

        Assert.True(result.Success);
        Assert.False(string.IsNullOrEmpty(result.DeviceToken));
        Assert.Equal(1, await _context.DeviceTrustTokens.CountAsync());
    }

    [Fact]
    public async Task RedeemDeviceTrustTokenAsync_ValidToken_RotatesAndReturnsNewSession()
    {
        var service = CreateService();
        var user = await CreateUserAsync();
        var issued = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata(null, null));

        var redeemed = await service.RedeemDeviceTrustTokenAsync(issued.DeviceToken!, new RequestMetadata(null, null));

        Assert.True(redeemed.Success, redeemed.ErrorMessage);
        Assert.False(string.IsNullOrEmpty(redeemed.AccessToken));
        Assert.False(string.IsNullOrEmpty(redeemed.DeviceToken));
        Assert.NotEqual(issued.DeviceToken, redeemed.DeviceToken);
    }

    [Fact]
    public async Task RedeemDeviceTrustTokenAsync_RotatedOutToken_IsRejected()
    {
        var service = CreateService();
        var user = await CreateUserAsync();
        var issued = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata(null, null));
        await service.RedeemDeviceTrustTokenAsync(issued.DeviceToken!, new RequestMetadata(null, null));

        // Reusing the original (now rotated-out) token must fail
        var secondAttempt = await service.RedeemDeviceTrustTokenAsync(issued.DeviceToken!, new RequestMetadata(null, null));

        Assert.False(secondAttempt.Success);
    }

    [Fact]
    public async Task RefreshTokenAsync_LoadsUserWithoutRoleGraph()
    {
        var service = CreateService();
        var user = await CreateUserAsync();
        _userRepo.Setup(r => r.FindByIdAsync(user.Id)).ReturnsAsync(user);
        var generator = new TokenGenerator(_options.Value.Jwt, _options.Value.Role, _options, new DefaultClaimsTransformer());
        var raw = generator.GenerateRefreshToken();
        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = generator.HashRefreshToken(raw),
            TokenFamily = Guid.NewGuid().ToString(), ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        await _context.SaveChangesAsync();

        var result = await service.RefreshTokenAsync(raw, new RequestMetadata(null, null));

        Assert.True(result.Success, result.ErrorMessage);
        _userRepo.Verify(r => r.FindByIdAsync(user.Id), Times.Once);
        _userRepo.Verify(r => r.GetByIdAsync(user.Id), Times.Never);
    }

    [Fact]
    public async Task RedeemDeviceTrustTokenAsync_UnknownToken_ReturnsFailure()
    {
        var service = CreateService();

        var result = await service.RedeemDeviceTrustTokenAsync("not-a-real-token", new RequestMetadata(null, null));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task ForgetDeviceTrustTokenAsync_RevokesToken()
    {
        var service = CreateService();
        var user = await CreateUserAsync();
        var issued = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata(null, null));

        await service.ForgetDeviceTrustTokenAsync(issued.DeviceToken!);

        var redeemed = await service.RedeemDeviceTrustTokenAsync(issued.DeviceToken!, new RequestMetadata(null, null));
        Assert.False(redeemed.Success);
    }

    [Fact]
    public async Task RevokeAllDeviceTrustTokensAsync_RevokesEveryTokenForThatUser()
    {
        var service = CreateService();
        var user = await CreateUserAsync();
        var t1 = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata(null, null));
        var t2 = await service.IssueDeviceTrustTokenAsync(user, new RequestMetadata(null, null));

        await service.RevokeAllDeviceTrustTokensAsync(user.Id);

        // RevokeAllForUserAsync writes via ExecuteUpdateAsync, bypassing the change tracker. t1/t2
        // are already tracked in this shared _context from the Issue calls above, so without clearing,
        // a same-context GetByHashAsync would return those stale (still-unrevoked) tracked instances
        // via identity resolution — a test-harness artifact, since production uses a fresh per-request
        // DbContext for the redeem call. Clear to force a real DB re-read, matching that reality.
        _context.ChangeTracker.Clear();

        Assert.False((await service.RedeemDeviceTrustTokenAsync(t1.DeviceToken!, new RequestMetadata(null, null))).Success);
        Assert.False((await service.RedeemDeviceTrustTokenAsync(t2.DeviceToken!, new RequestMetadata(null, null))).Success);
    }
}
