using Xunit;
using Moq;
using Zhmdff.Auth;
using System.Threading.Channels;

namespace Zhmdff.Auth.Tests.Strategies;

public class DefaultAuditLoggerTests
{
    private static DefaultAuditLogger CreateLogger(
        IAuditLogRepository repo,
        Channel<AuditLog> channel,
        bool enableBatchLogging = true,
        bool enableAuditLogging = true)
    {
        var options = new AuditOptions
        {
            EnableAuditLogging = enableAuditLogging,
            EnableBatchLogging = enableBatchLogging,
            BatchSize = 100,
            FlushIntervalSeconds = 5
        };
        return new DefaultAuditLogger(repo, options, channel);
    }

    [Fact]
    public async Task LogAsync_BatchEnabled_WritesToChannelNotRepo()
    {
        var repo = new Mock<IAuditLogRepository>();
        var channel = Channel.CreateUnbounded<AuditLog>();
        var logger = CreateLogger(repo.Object, channel, enableBatchLogging: true);

        await logger.LogAsync("Login", true, userId: Guid.NewGuid());

        Assert.True(channel.Reader.TryRead(out var entry));
        Assert.Equal("Login", entry.ActionType);
        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Never);
        repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task LogAsync_BatchDisabled_WritesDirectlyToRepo()
    {
        var repo = new Mock<IAuditLogRepository>();
        repo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .ReturnsAsync((AuditLog l) => l);
        var channel = Channel.CreateUnbounded<AuditLog>();
        var logger = CreateLogger(repo.Object, channel, enableBatchLogging: false);

        await logger.LogAsync("Login", true, saveChanges: true);

        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Once);
        repo.Verify(r => r.SaveChangesAsync(), Times.Once);
        Assert.False(channel.Reader.TryRead(out _));
    }

    [Fact]
    public async Task LogAsync_AuditLoggingDisabled_DoesNothing()
    {
        var repo = new Mock<IAuditLogRepository>();
        var channel = Channel.CreateUnbounded<AuditLog>();
        var logger = CreateLogger(repo.Object, channel, enableAuditLogging: false);

        await logger.LogAsync("Login", true);

        repo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Never);
        Assert.False(channel.Reader.TryRead(out _));
    }
}
