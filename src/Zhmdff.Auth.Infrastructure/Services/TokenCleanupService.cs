using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

/// <summary>Deletes old refresh tokens, device tokens, codes and audit entries at startup and then at a fixed interval.</summary>
public class TokenCleanupService<TUser> : BackgroundService where TUser : BaseAuthUser
{
    private const int ChunkSize = 1000;
    private const int KeepTokensDays = 30;
    private const int KeepCodesDays = 2; // the daily limit for sending codes counts the last 24 hours

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TokenCleanupService<TUser>> _logger;

    public TokenCleanupService(IServiceProvider serviceProvider, ILogger<TokenCleanupService<TUser>> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Token Cleanup Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            await CleanAsync(stoppingToken);

            var options = _serviceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;
            await Task.Delay(TimeSpan.FromHours(options.RefreshToken.TokenCleanupIntervalHours), stoppingToken);
        }
    }

    /// <summary>One cleanup run.</summary>
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var tokensBefore = now.AddDays(-KeepTokensDays);

        await DeleteAsync("refresh tokens", s => s.GetRequiredService<IRefreshTokenRepository>().DeleteExpiredChunkedAsync(tokensBefore, ChunkSize), cancellationToken);
        await DeleteAsync("device tokens", s => s.GetRequiredService<IDeviceTrustTokenRepository>().DeleteExpiredChunkedAsync(tokensBefore, ChunkSize), cancellationToken);
        await DeleteAsync("codes", async s =>
        {
            await s.GetRequiredService<IPasswordResetOtpRepository>().DeleteExpiredAsync(now.AddDays(-KeepCodesDays));
            await s.GetRequiredService<IUnitOfWork<TUser>>().SaveChangesAsync(cancellationToken);
            return 0;
        }, cancellationToken);

        var retentionDays = _serviceProvider.GetRequiredService<AuditOptions>().RetentionDays;
        if (retentionDays > 0)
            await DeleteAsync("audit entries", s => s.GetRequiredService<IAuditLogRepository>().DeleteOlderThanAsync(now.AddDays(-retentionDays), ChunkSize), cancellationToken);
    }

    private async Task DeleteAsync(string what, Func<IServiceProvider, Task<int>> deleteChunk, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var total = 0;
            int deleted;
            do
            {
                deleted = await deleteChunk(scope.ServiceProvider);
                total += deleted;
                if (deleted == ChunkSize) await Task.Delay(100, cancellationToken); // Small pause to breathe
            } while (deleted == ChunkSize);

            if (total > 0) _logger.LogInformation("Deleted {Total} old {What}", total, what);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Error occurred while deleting old {What}", what);
        }
    }
}
