using Xunit;
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;

namespace Zhmdff.Auth.Tests.Strategies;

// Pins the bulk-revoke contract on every TFM: net8 uses ExecuteUpdateAsync, net6 a load-and-save fallback.
public class TokenRevocationTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
    private readonly DbContextOptions<AuthDbContext<ZhmdffAuthUser>> _opts;
    private readonly AuthDbContext<ZhmdffAuthUser> _context;
    private readonly RefreshTokenRepository<ZhmdffAuthUser> _refresh;
    private readonly DeviceTrustTokenRepository<ZhmdffAuthUser> _device;

    public TokenRevocationTests()
    {
        _opts = new DbContextOptionsBuilder<AuthDbContext<ZhmdffAuthUser>>().UseSqlite($"Data Source={_dbPath}").Options;
        _context = new AuthDbContext<ZhmdffAuthUser>(_opts);
        _context.Database.EnsureCreated();
        _refresh = new RefreshTokenRepository<ZhmdffAuthUser>(_context);
        _device = new DeviceTrustTokenRepository<ZhmdffAuthUser>(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { }
    }

    private async Task<Guid> UserAsync(string email)
    {
        var u = new ZhmdffAuthUser { Id = Guid.NewGuid(), Email = email, UserName = email };
        _context.Users.Add(u);
        await _context.SaveChangesAsync();
        return u.Id;
    }

    private static RefreshToken Rt(Guid user, string hash, string? family = null) =>
        new() { UserId = user, TokenHash = hash, TokenFamily = family, ExpiresAt = DateTime.UtcNow.AddDays(7) };

    private async Task<RefreshToken> ReloadRt(string hash)
    {
        await using var fresh = new AuthDbContext<ZhmdffAuthUser>(_opts);
        return await fresh.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == hash);
    }

    private async Task<DeviceTrustToken> ReloadDt(string hash)
    {
        await using var fresh = new AuthDbContext<ZhmdffAuthUser>(_opts);
        return await fresh.DeviceTrustTokens.AsNoTracking().SingleAsync(t => t.TokenHash == hash);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_RevokesOnlyThatUsersActiveTokens()
    {
        var a = await UserAsync("a@t.com");
        var b = await UserAsync("b@t.com");
        _context.RefreshTokens.AddRange(Rt(a, "a1"), Rt(a, "a2"), Rt(b, "b1"));
        await _context.SaveChangesAsync();

        await _refresh.RevokeAllForUserAsync(a, "pw-change");

        Assert.True((await ReloadRt("a1")).IsRevoked);
        Assert.True((await ReloadRt("a2")).IsRevoked);
        Assert.False((await ReloadRt("b1")).IsRevoked);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_SetsRevokedAtAndReplacedByTokenToReason()
    {
        var a = await UserAsync("a@t.com");
        _context.RefreshTokens.Add(Rt(a, "a1"));
        await _context.SaveChangesAsync();

        await _refresh.RevokeAllForUserAsync(a, "pw-change");

        var t = await ReloadRt("a1");
        Assert.Equal("pw-change", t.ReplacedByToken);
        Assert.NotNull(t.RevokedAt);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_KeepsOriginalRevokedAtOfAlreadyRevokedTokens()
    {
        var a = await UserAsync("a@t.com");
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var already = Rt(a, "a1");
        already.IsRevoked = true;
        already.RevokedAt = old;
        already.ReplacedByToken = "original";
        _context.RefreshTokens.Add(already);
        await _context.SaveChangesAsync();

        await _refresh.RevokeAllForUserAsync(a, "pw-change");

        var t = await ReloadRt("a1");
        Assert.Equal(old, t.RevokedAt);
        Assert.Equal("original", t.ReplacedByToken);
    }

    [Fact]
    public async Task RevokeFamilyAsync_RevokesOnlyThatFamily()
    {
        var a = await UserAsync("a@t.com");
        _context.RefreshTokens.AddRange(Rt(a, "f1a", "fam1"), Rt(a, "f1b", "fam1"), Rt(a, "f2a", "fam2"));
        await _context.SaveChangesAsync();

        await _refresh.RevokeFamilyAsync("fam1");

        Assert.True((await ReloadRt("f1a")).IsRevoked);
        Assert.True((await ReloadRt("f1b")).IsRevoked);
        Assert.False((await ReloadRt("f2a")).IsRevoked);
    }

    [Fact]
    public async Task Device_RevokeAllForUserAsync_KeepsOriginalRevokedAtOfAlreadyRevokedTokens()
    {
        var a = await UserAsync("a@t.com");
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _context.DeviceTrustTokens.AddRange(
            new DeviceTrustToken { UserId = a, TokenHash = "d1", ExpiresAt = DateTime.UtcNow.AddDays(9), IsRevoked = true, RevokedAt = old },
            new DeviceTrustToken { UserId = a, TokenHash = "d2", ExpiresAt = DateTime.UtcNow.AddDays(9) });
        await _context.SaveChangesAsync();

        await _device.RevokeAllForUserAsync(a);

        Assert.Equal(old, (await ReloadDt("d1")).RevokedAt);
        Assert.True((await ReloadDt("d2")).IsRevoked);
        Assert.NotNull((await ReloadDt("d2")).RevokedAt);
    }
}
