using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class TokenCleanupService<TUser> : BackgroundService where TUser : BaseAuthUser
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TokenCleanupService<TUser>> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(24);

    public TokenCleanupService(IServiceProvider serviceProvider, ILogger<TokenCleanupService<TUser>> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Token Cleanup Service started");

        var options = _serviceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;
        var interval = TimeSpan.FromHours(options.RefreshToken.TokenCleanupIntervalHours);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var tokenRepository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
                var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext<TUser>>();

                await tokenRepository.DeleteExpiredAsync(DateTime.UtcNow.AddDays(-30));
                await dbContext.SaveChangesAsync();
                _logger.LogInformation("Cleanup of expired tokens completed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while cleaning up expired tokens");
            }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
