using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class DefaultAuditLogger : IAuditLogger
{
    private readonly IAuditLogRepository _repository;
    private readonly AuditOptions _options;

    public DefaultAuditLogger(IAuditLogRepository repository, AuditOptions options)
    {
        _repository = repository;
        _options = options;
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
        if (!_options.EnableAuditLogging) return;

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