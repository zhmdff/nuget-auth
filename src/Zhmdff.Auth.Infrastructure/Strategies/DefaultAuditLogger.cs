using System.Text.Json;
using System.Threading.Channels;

namespace Zhmdff.Auth;

public class DefaultAuditLogger : IAuditLogger
{
    private readonly IAuditLogRepository _repository;
    private readonly AuditOptions _options;
    private readonly Channel<AuditLog> _channel;

    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };

    public DefaultAuditLogger(
        IAuditLogRepository repository,
        AuditOptions options,
        Channel<AuditLog> channel)
    {
        _repository = repository;
        _options = options;
        _channel = channel;
    }

    public async Task LogAsync(
        string actionType,
        bool isSuccess,
        string? entityName = null,
        string? entityId = null,
        string? failureReason = null,
        Guid? userId = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? identifier = null,
        Dictionary<string, string?>? details = null,
        bool saveChanges = true)
    {
        if (!_options.EnableAuditLogging) return;

        string? additionalData = null;
        if (details != null && details.Count > 0)
            additionalData = JsonSerializer.Serialize(details, _jsonOptions);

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
            Identifier = identifier,
            AdditionalData = additionalData,
            Timestamp = DateTime.UtcNow
        };

        if (_options.EnableBatchLogging)
        {
            _channel.Writer.TryWrite(log);
            return;
        }

        await _repository.CreateAsync(log);
        if (saveChanges)
            await _repository.SaveChangesAsync();
    }
}
