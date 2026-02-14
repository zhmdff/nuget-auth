using AuthPackage.Entities;
using AuthPackage.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AuthPackage.Services
{
    public class TokenCleanupService<TUser> : BackgroundService where TUser : BaseUser
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<TokenCleanupService<TUser>> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromHours(1);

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
                    var tokenRepository = scope.ServiceProvider.GetRequiredService<IRefreshTokenRepository<TUser>>();

                    var deletedCount = await tokenRepository.DeleteExpiredTokensAsync();
                    
                    if (deletedCount > 0)
                    {
                        _logger.LogInformation("Deleted {Count} expired refresh tokens", deletedCount);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while cleaning up expired tokens");
                }

                await Task.Delay(_interval, stoppingToken);
            }

            _logger.LogInformation("Token Cleanup Service stopped");
        }
    }
}
