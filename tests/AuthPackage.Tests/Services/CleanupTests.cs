using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class CleanupTests : IDisposable
{
    private const string Email = "user@example.com";
    private SqliteAuthHost _host = new(o => { o.RefreshToken.ReuseGraceSeconds = 0; o.DeviceTrust.Enabled = true; });

    public void Dispose() => _host.Dispose();

    private void Restart(Action<AuthPackageOptions> configure)
    {
        _host.Dispose();
        _host = new SqliteAuthHost(o => { o.RefreshToken.ReuseGraceSeconds = 0; o.DeviceTrust.Enabled = true; configure(o); });
    }

    private Task<int> CleanAsync() => _host.ServiceAsync<IEnumerable<IHostedService>, int>(async all =>
    {
        await all.OfType<TokenCleanupService<ZhmdffAuthUser>>().Single().CleanAsync(CancellationToken.None);
        return 0;
    });

    private Task<AuthResult> LoginAsync() => _host.CallAsync(a => a.LoginAsync(new LoginRequest(Email, SqliteAuthHost.Password, true), SqliteAuthHost.Metadata));
    private Task<AuthResult> RefreshAsync(string token) => _host.CallAsync(a => a.RefreshTokenAsync(token, SqliteAuthHost.Metadata));

    [Fact]
    public async Task ReusingAnOldRevokedToken_StillEndsTheSession_AfterACleanup()
    {
        await _host.CreateUserAsync(Email);
        var stolen = (await LoginAsync()).RefreshToken!;
        var current = (await RefreshAsync(stolen)).RefreshToken!;

        await CleanAsync();

        Assert.False((await RefreshAsync(stolen)).Success);
        Assert.False((await RefreshAsync(current)).Success);
    }

    [Fact]
    public async Task RefreshAndDeviceTokens_AreDeleted_30DaysAfterTheyStoppedWorking()
    {
        var user = await _host.CreateUserAsync(Email);
        var now = DateTime.UtcNow;
        var cases = new (string Name, DateTime Expires, DateTime? Revoked)[]
        {
            ("active", now.AddDays(5), null),
            ("expired-recently", now.AddDays(-29), null),
            ("expired-long-ago", now.AddDays(-31), null),
            ("revoked-recently", now.AddDays(5), now.AddDays(-29)),
            ("revoked-long-ago", now.AddDays(5), now.AddDays(-31)),
        };
        await _host.DbAsync(async db =>
        {
            foreach (var (name, expires, revoked) in cases)
            {
                db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = name, TokenFamily = name, ExpiresAt = expires, IsRevoked = revoked != null, RevokedAt = revoked });
                db.DeviceTrustTokens.Add(new DeviceTrustToken { UserId = user.Id, TokenHash = name, ExpiresAt = expires, IsRevoked = revoked != null, RevokedAt = revoked });
            }
            return await db.SaveChangesAsync();
        });

        await CleanAsync();

        var expected = new[] { "active", "expired-recently", "revoked-recently" };
        Assert.Equal(expected, await _host.DbAsync(db => db.RefreshTokens.Select(t => t.TokenHash).OrderBy(h => h).ToArrayAsync()));
        Assert.Equal(expected, await _host.DbAsync(db => db.DeviceTrustTokens.Select(t => t.TokenHash).OrderBy(h => h).ToArrayAsync()));
    }

    [Fact]
    public async Task Codes_AreDeletedAfterTwoDays_SoTheDailyLimitStillCounts()
    {
        var user = await _host.CreateUserAsync(Email);
        var now = DateTime.UtcNow;
        await _host.DbAsync(async db =>
        {
            foreach (var (hash, age, used) in new[] { ("new", 0, false), ("yesterday", 1, true), ("used-old", 3, true), ("expired-old", 3, false) })
                db.PasswordResetOtps.Add(new PasswordResetOtp { UserId = user.Id, OtpHash = hash, CreatedAt = now.AddDays(-age), ExpiresAt = now.AddDays(-age).AddMinutes(15), IsUsed = used });
            return await db.SaveChangesAsync();
        });

        await CleanAsync();

        Assert.Equal(new[] { "new", "yesterday" }, await _host.DbAsync(db => db.PasswordResetOtps.Select(o => o.OtpHash).OrderBy(h => h).ToArrayAsync()));
    }

    private Task<int> AddAuditLogsAsync(int count, int ageInDays) => _host.DbAsync(db =>
    {
        db.AuditLogs.AddRange(Enumerable.Range(0, count).Select(_ => new AuditLog { ActionType = "Old", Timestamp = DateTime.UtcNow.AddDays(-ageInDays) }));
        return db.SaveChangesAsync();
    });

    [Fact]
    public async Task AuditLogs_OlderThanTheLimit_AreGoneAfterOneRun()
    {
        Restart(o => o.Audit.RetentionDays = 90);
        await AddAuditLogsAsync(2100, 91); // more than two groups
        await AddAuditLogsAsync(3, 89);

        await CleanAsync();

        Assert.Equal(3, await _host.DbAsync(db => db.AuditLogs.CountAsync()));
    }

    [Fact]
    public async Task AuditLogs_AreKeptForever_ByDefault()
    {
        await AddAuditLogsAsync(2, 5000);
        await CleanAsync();
        Assert.Equal(2, await _host.DbAsync(db => db.AuditLogs.CountAsync()));
    }

    [Theory]
    [InlineData(true, new[] { true, false })]
    [InlineData(false, new[] { false })]
    public async Task LogTokenRefresh_LeavesOnlyFailuresWhenOff(bool enabled, bool[] logged)
    {
        Restart(o => o.Audit.LogTokenRefresh = enabled);
        await _host.CreateUserAsync(Email);
        var token = (await LoginAsync()).RefreshToken!;

        await RefreshAsync(token);
        await RefreshAsync("unknown");

        Assert.Equal(logged, _host.DrainAudit().Where(l => l.ActionType == "TokenRefresh").Select(l => l.IsSuccess));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeactivatingOrDeletingAUser_EndsTheirSessionsOnly(bool delete)
    {
        var user = await _host.CreateUserAsync(Email);
        var other = await _host.CreateUserAsync("other@example.com");
        await LoginAsync();
        await _host.CallAsync(a => a.LoginAsync(new LoginRequest("other@example.com", SqliteAuthHost.Password, true), SqliteAuthHost.Metadata));
        var admin = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "SuperAdmin") }, "test"));

        var result = await _host.ServiceAsync<IAdminService, Result>(a => delete
            ? a.SoftDeleteUserAsync(admin, user.Id, Guid.NewGuid())
            : a.SetUserStatusAsync(admin, user.Id, false, Guid.NewGuid()));

        Assert.True(result.Success, result.ErrorMessage);
        Assert.False((await _host.GetUserAsync(user.Id)).IsActive);
        Assert.Equal(new[] { other.Id }, await _host.DbAsync(db => db.RefreshTokens.Where(t => !t.IsRevoked).Select(t => t.UserId).ToArrayAsync()));
        Assert.Equal(new[] { other.Id }, await _host.DbAsync(db => db.DeviceTrustTokens.Where(t => !t.IsRevoked).Select(t => t.UserId).ToArrayAsync()));
    }

    [Fact]
    public async Task ActivatingAUser_KeepsTheirSessions()
    {
        var user = await _host.CreateUserAsync(Email);
        var token = (await LoginAsync()).RefreshToken!;
        var admin = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "SuperAdmin") }, "test"));

        await _host.ServiceAsync<IAdminService, Result>(a => a.SetUserStatusAsync(admin, user.Id, true, Guid.NewGuid()));

        Assert.True((await RefreshAsync(token)).Success);
    }
}
