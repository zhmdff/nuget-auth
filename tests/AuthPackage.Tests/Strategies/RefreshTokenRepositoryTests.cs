using Xunit;
using Microsoft.EntityFrameworkCore;
using Zhmdff.Auth;
using System.IO;

namespace Zhmdff.Auth.Tests.Strategies;

public class RefreshTokenRepositoryTests : IDisposable
{
    private readonly AuthDbContext<ZhmdffAuthUser> _context;
    private readonly RefreshTokenRepository<ZhmdffAuthUser> _repo;
    private readonly string _dbPath;

    public RefreshTokenRepositoryTests()
    {
        // Use SQLite instead of InMemory since ExecuteUpdateAsync is not supported by InMemory provider
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        var opts = new DbContextOptionsBuilder<AuthDbContext<ZhmdffAuthUser>>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _context = new AuthDbContext<ZhmdffAuthUser>(opts);
        _context.Database.EnsureCreated();
        _repo = new RefreshTokenRepository<ZhmdffAuthUser>(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
    }

    private RefreshToken MakeToken(Guid userId, string family, bool revoked = false) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TokenHash = Guid.NewGuid().ToString(),
        TokenFamily = family,
        ExpiresAt = DateTime.UtcNow.AddDays(7),
        IsRevoked = revoked
    };

    [Fact]
    public async Task RevokeFamilyAsync_RevokesAllActiveTokensInFamily()
    {
        var family = "fam-1";
        var userId = Guid.NewGuid();

        // Create user first due to foreign key constraint
        var user = new ZhmdffAuthUser { Id = userId, Email = "test1@test.com", UserName = "test1" };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        _context.RefreshTokens.AddRange(
            MakeToken(userId, family),
            MakeToken(userId, family),
            MakeToken(userId, "other-family")
        );
        await _context.SaveChangesAsync();

        await _repo.RevokeFamilyAsync(family);

        // ExecuteUpdateAsync bypasses change tracking, so refresh context to see updated values
        _context.ChangeTracker.Clear();
        var tokens = await _context.RefreshTokens.ToListAsync();
        Assert.True(tokens.Where(t => t.TokenFamily == family).All(t => t.IsRevoked));
        Assert.False(tokens.First(t => t.TokenFamily == "other-family").IsRevoked);
    }

    [Fact]
    public async Task RevokeFamilyAsync_AlreadyRevokedTokens_Unchanged()
    {
        var family = "fam-2";
        var userId = Guid.NewGuid();

        // Create user first due to foreign key constraint
        var user = new ZhmdffAuthUser { Id = userId, Email = "test2@test.com", UserName = "test2" };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var token = MakeToken(userId, family, revoked: true);
        token.RevokedAt = DateTime.UtcNow.AddHours(-1);
        _context.RefreshTokens.Add(token);
        await _context.SaveChangesAsync();

        await _repo.RevokeFamilyAsync(family);

        var saved = await _context.RefreshTokens.FirstAsync();
        // RevokedAt should NOT be updated since the token was already revoked (WHERE clause excludes it)
        Assert.True(saved.RevokedAt <= DateTime.UtcNow.AddMinutes(-50));
    }

    [Fact]
    public async Task RevokeAllForUserAsync_RevokesAllActiveUserTokens()
    {
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        // Create users first due to foreign key constraint
        var user1 = new ZhmdffAuthUser { Id = userId, Email = "test3@test.com", UserName = "test3" };
        var user2 = new ZhmdffAuthUser { Id = otherId, Email = "test4@test.com", UserName = "test4" };
        _context.Users.AddRange(user1, user2);
        await _context.SaveChangesAsync();

        _context.RefreshTokens.AddRange(
            MakeToken(userId, "f1"),
            MakeToken(userId, "f2"),
            MakeToken(otherId, "f3")
        );
        await _context.SaveChangesAsync();

        await _repo.RevokeAllForUserAsync(userId, "PASSWORD_RESET");

        // ExecuteUpdateAsync bypasses change tracking, so refresh context to see updated values
        _context.ChangeTracker.Clear();
        var tokens = await _context.RefreshTokens.ToListAsync();
        Assert.True(tokens.Where(t => t.UserId == userId).All(t => t.IsRevoked));
        Assert.True(tokens.Where(t => t.UserId == userId).All(t => t.ReplacedByToken == "PASSWORD_RESET"));
        Assert.False(tokens.First(t => t.UserId == otherId).IsRevoked);
    }
}
