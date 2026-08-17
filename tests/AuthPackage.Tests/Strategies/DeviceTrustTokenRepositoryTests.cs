using Xunit;
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;
using System.IO;

namespace Zhmdff.Auth.Tests.Strategies;

public class DeviceTrustTokenRepositoryTests : IDisposable
{
    private readonly AuthDbContext<ZhmdffAuthUser> _context;
    private readonly DeviceTrustTokenRepository<ZhmdffAuthUser> _repo;
    private readonly string _dbPath;

    public DeviceTrustTokenRepositoryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        var opts = new DbContextOptionsBuilder<AuthDbContext<ZhmdffAuthUser>>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _context = new AuthDbContext<ZhmdffAuthUser>(opts);
        _context.Database.EnsureCreated();
        _repo = new DeviceTrustTokenRepository<ZhmdffAuthUser>(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
    }

    private async Task<Guid> CreateUserAsync(string email)
    {
        var user = new ZhmdffAuthUser { Id = Guid.NewGuid(), Email = email, UserName = email };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return user.Id;
    }

    [Fact]
    public async Task GetByHashAsync_ReturnsMatchingToken()
    {
        var userId = await CreateUserAsync("dt1@test.com");
        var token = new DeviceTrustToken { UserId = userId, TokenHash = "hash-1", ExpiresAt = DateTime.UtcNow.AddDays(90) };
        await _repo.CreateAsync(token);
        await _context.SaveChangesAsync();

        var found = await _repo.GetByHashAsync("hash-1");

        Assert.NotNull(found);
        Assert.Equal(userId, found!.UserId);
    }

    [Fact]
    public async Task RevokeAsync_RevokesOnlyThatToken()
    {
        var userId = await CreateUserAsync("dt2@test.com");
        var t1 = new DeviceTrustToken { UserId = userId, TokenHash = "hash-a", ExpiresAt = DateTime.UtcNow.AddDays(90) };
        var t2 = new DeviceTrustToken { UserId = userId, TokenHash = "hash-b", ExpiresAt = DateTime.UtcNow.AddDays(90) };
        await _repo.CreateAsync(t1);
        await _repo.CreateAsync(t2);
        await _context.SaveChangesAsync();

        await _repo.RevokeAsync(t1.Id);

        _context.ChangeTracker.Clear();
        var reloaded1 = await _repo.GetByHashAsync("hash-a");
        var reloaded2 = await _repo.GetByHashAsync("hash-b");
        Assert.True(reloaded1!.IsRevoked);
        Assert.False(reloaded2!.IsRevoked);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_RevokesAllActiveTokensForThatUserOnly()
    {
        var userId = await CreateUserAsync("dt3@test.com");
        var otherId = await CreateUserAsync("dt4@test.com");
        await _repo.CreateAsync(new DeviceTrustToken { UserId = userId, TokenHash = "hash-c", ExpiresAt = DateTime.UtcNow.AddDays(90) });
        await _repo.CreateAsync(new DeviceTrustToken { UserId = userId, TokenHash = "hash-d", ExpiresAt = DateTime.UtcNow.AddDays(90) });
        await _repo.CreateAsync(new DeviceTrustToken { UserId = otherId, TokenHash = "hash-e", ExpiresAt = DateTime.UtcNow.AddDays(90) });
        await _context.SaveChangesAsync();

        await _repo.RevokeAllForUserAsync(userId);

        _context.ChangeTracker.Clear();
        Assert.True((await _repo.GetByHashAsync("hash-c"))!.IsRevoked);
        Assert.True((await _repo.GetByHashAsync("hash-d"))!.IsRevoked);
        Assert.False((await _repo.GetByHashAsync("hash-e"))!.IsRevoked);
    }
}
