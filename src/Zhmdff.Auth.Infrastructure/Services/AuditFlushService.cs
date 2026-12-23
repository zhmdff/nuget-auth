using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Threading.Channels;

namespace Zhmdff.Auth;

public class AuditFlushService : BackgroundService
{
    private readonly Channel<AuditLog> _channel;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AuditOptions _options;
    private readonly ILogger<AuditFlushService> _logger;
    private readonly RecentlyErasedUsers _erasedUsers;

    public AuditFlushService(
        Channel<AuditLog> channel,
        IServiceScopeFactory scopeFactory,
        AuditOptions options,
        ILogger<AuditFlushService> logger,
        RecentlyErasedUsers erasedUsers)
    {
        _channel = channel;
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
        _erasedUsers = erasedUsers;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EnableBatchLogging) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var batch = new List<AuditLog>(_options.BatchSize);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.FlushIntervalSeconds));

            try
            {
                while (batch.Count < _options.BatchSize)
                    batch.Add(await _channel.Reader.ReadAsync(timeoutCts.Token));
            }
            catch (OperationCanceledException)
            {
                // Either the interval elapsed or the host is stopping — flush what we have
            }

            if (batch.Count > 0)
                await PersistAsync(batch);
        }
    }

    // Drains here and not in ExecuteAsync: on .NET 10 a host that stops early never runs ExecuteAsync.
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        var remaining = new List<AuditLog>();
        while (_channel.Reader.TryRead(out var log))
            remaining.Add(log);

        if (remaining.Count > 0)
            await PersistAsync(remaining);
    }

    internal async Task PersistAsync(List<AuditLog> batch)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
            foreach (var log in batch)
            {
                _erasedUsers.ClearIfErased(log);
                await repo.CreateAsync(log);
            }
            await repo.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to flush {Count} audit log entries", batch.Count);
        }
    }
}
