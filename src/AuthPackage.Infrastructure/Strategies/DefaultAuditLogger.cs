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

    public async Task LogAsync(
        string actionType,
        bool isSuccess,
        string? entityName = null,
        string? entityId = null,
        string? failureReason = null,
        Guid? userId = null,
        string? ipAddress = null,
        string? userAgent = null)
    {
        if (!_options.Audit.EnableAuditLogging) return;

        var log = new AuditLog
        {
            ActionType = actionType,
            IsSuccess = isSuccess,
            EntityName = entityName,
            EntityId = entityId,
            FailureReason = failureReason,
            UserId = userId,
            IPAddress = ipAddress,
            UserAgent = userAgent,
            Timestamp = DateTime.UtcNow
        };

        await _repository.CreateAsync(log);
    }
}
