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
            new Mock<ILogger<AuditFlushService>>().Object);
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
        var service = new AuditFlushService(channel, CreateScopeFactory(repo.Object), options, logger.Object);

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
}
