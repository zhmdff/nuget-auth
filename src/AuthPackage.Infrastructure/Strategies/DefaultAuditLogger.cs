using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Options;

namespace AuthPackage.Infrastructure.Strategies;

public class DefaultAuditLogger : IAuditLogger
{
    private readonly IAuditLogRepository _repository;
    private readonly AuthPackageOptions _options;

    public DefaultAuditLogger(IAuditLogRepository repository, IOptions<AuthPackageOptions> options)
    {
        _repository = repository;
        _options = options.Value;
    }

    public async Task LogAsync(string action, string? entityName = null, string? entityId = null, string? oldValue = null, string? newValue = null, int? userId = null, string? ipAddress = null, string? userAgent = null)
    {
        if (!_options.Audit.EnableAuditLogging) return;

        var log = new AuditLog
        {
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValue = oldValue,
            NewValue = newValue,
            UserId = userId,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow
        };

        await _repository.CreateAsync(log);
    }
}
