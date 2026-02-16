using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AuthPackage.Infrastructure.Services;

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

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var tokenRepository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository>();
                
                await tokenRepository.DeleteExpiredAsync(DateTime.UtcNow.AddDays(-30)); // Keep logs for 30 days
                _logger.LogInformation("Cleanup of expired tokens completed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while cleaning up expired tokens");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }
}
