using Xunit;
using Moq;
using Zhmdff.Auth;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth.Tests.Services;

public class AuditFlushServiceTests
{
    private static IServiceScopeFactory CreateScopeFactory(IAuditLogRepository repo)
    {
        var provider = new Mock<IServiceProvider>();
        provider.Setup(p => p.GetService(typeof(IAuditLogRepository))).Returns(repo);

        var scope = new Mock<IServiceScope>();
        scope.Setup(s => s.ServiceProvider).Returns(provider.Object);
        scope.Setup(s => s.Dispose());

        var factory = new Mock<IServiceScopeFactory>();
        factory.Setup(f => f.CreateScope()).Returns(scope.Object);
        return factory.Object;
    }

    private static AuditFlushService CreateService(
        Channel<AuditLog> channel,
        IAuditLogRepository repo,
        int batchSize = 100,
        int flushInterval = 5)
    {
        var options = new AuditOptions
        {
            EnableBatchLogging = true,
            BatchSize = batchSize,
            FlushIntervalSeconds = flushInterval
        };
        return new AuditFlushService(
            channel,
            CreateScopeFactory(repo),
            options,
            new Mock<ILogger<AuditFlushService>>().Object,
            new RecentlyErasedUsers());
    }

    [Fact]
    public async Task PersistAsync_CallsCreateAsyncForEachEntry()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .ReturnsAsync((AuditLog l) => l);
        var service = CreateService(channel, repo.Object);

        var batch = new List<AuditLog>
        {
            new() { ActionType = "Login", IsSuccess = true },
            new() { ActionType = "Logout", IsSuccess = true }
        };

        await service.PersistAsync(batch);

        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Exactly(2));
    }

    [Fact]
    public async Task PersistAsync_CallsSaveChangesAsyncOnce()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .ReturnsAsync((AuditLog l) => l);
        var service = CreateService(channel, repo.Object);

        var batch = new List<AuditLog>
        {
            new() { ActionType = "A" },
            new() { ActionType = "B" },
            new() { ActionType = "C" }
        };

        await service.PersistAsync(batch);

        repo.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task PersistAsync_DbFailure_LogsErrorWithoutThrowing()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .ThrowsAsync(new InvalidOperationException("DB error"));
        var logger = new Mock<ILogger<AuditFlushService>>();
        var options = new AuditOptions { EnableBatchLogging = true, BatchSize = 100, FlushIntervalSeconds = 5 };
        var service = new AuditFlushService(channel, CreateScopeFactory(repo.Object), options, logger.Object, new RecentlyErasedUsers());

        // Should not throw
        await service.PersistAsync(new List<AuditLog> { new() { ActionType = "X" } });

        logger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_StopsCleanlyOnCancellation()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .ReturnsAsync((AuditLog l) => l);
        var service = CreateService(channel, repo.Object, flushInterval: 1);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await service.StartAsync(cts.Token);
        await Task.Delay(350);
        await service.StopAsync(CancellationToken.None);
        // No exception = pass
    }

    [Fact]
    public async Task ExecuteAsync_FlushesWhenIntervalElapsesWithPartialBatch()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync((AuditLog l) => l);
        // Use batchSize=10 but write only 2 — should flush after interval
        var service = CreateService(channel, repo.Object, batchSize: 10, flushInterval: 1);

        using var cts = new CancellationTokenSource();
        var running = service.StartAsync(cts.Token);

        // Write 2 entries (less than batchSize of 10)
        await channel.Writer.WriteAsync(new AuditLog { ActionType = "A" });
        await channel.Writer.WriteAsync(new AuditLog { ActionType = "B" });

        // Wait longer than the flush interval (1s) for the batch to be flushed
        await Task.Delay(1500);
        await service.StopAsync(CancellationToken.None);
        await running;

        // Both entries should have been persisted via SaveChangesAsync
        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Exactly(2));
        repo.Verify(r => r.SaveChangesAsync(), Times.AtLeastOnce);
    }

    [Fact]
    public async Task ExecuteAsync_DrainsPendingEntriesOnShutdown()
    {
        var channel = Channel.CreateUnbounded<AuditLog>();
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync((AuditLog l) => l);
        // Large batchSize so entries won't flush before we stop
        var service = CreateService(channel, repo.Object, batchSize: 100, flushInterval: 60);

        using var cts = new CancellationTokenSource();
        await service.StartAsync(cts.Token);

        // Write 3 entries — should stay in channel since batch isn't full yet
        await channel.Writer.WriteAsync(new AuditLog { ActionType = "X" });
        await channel.Writer.WriteAsync(new AuditLog { ActionType = "Y" });
        await channel.Writer.WriteAsync(new AuditLog { ActionType = "Z" });

        // Immediately stop — drain should flush them
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Drain should have persisted all 3 entries
        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Exactly(3));
        repo.Verify(r => r.SaveChangesAsync(), Times.AtLeastOnce);
    }
}
