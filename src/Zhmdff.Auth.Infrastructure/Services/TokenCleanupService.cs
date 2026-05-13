using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class TokenCleanupService<TUser> : BackgroundService where TUser : BaseAuthUser
{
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
            var options = _serviceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;
            var interval = TimeSpan.FromHours(options.RefreshToken.TokenCleanupIntervalHours);

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var tokenRepository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();

                int totalDeleted = 0;
                int deletedInBatch;
                const int chunkSize = 1000;

                do
                {
                    deletedInBatch = await tokenRepository.DeleteExpiredChunkedAsync(DateTime.UtcNow.AddDays(-30), chunkSize);
                    totalDeleted += deletedInBatch;
                    
                    if (deletedInBatch > 0)
                    {
                        _logger.LogDebug("Deleted batch of {Count} tokens. Total deleted so far: {Total}", deletedInBatch, totalDeleted);
                        await Task.Delay(100, stoppingToken); // Small pause to breathe
                    }
                } while (deletedInBatch >= chunkSize && !stoppingToken.IsCancellationRequested);

                if (totalDeleted > 0)
                {
                    _logger.LogInformation("Cleanup of expired tokens completed. Total deleted: {Total}", totalDeleted);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while cleaning up expired tokens");
            }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
