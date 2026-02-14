using AuthPackage.Entities;

namespace AuthPackage.Interfaces
{
    public interface IAuditLogRepository
    {
        Task LogEventAsync(AuditLog auditLog);
        Task<IEnumerable<AuditLog>> GetUserAuditLogsAsync(int userId, int count = 10);
        Task<IEnumerable<AuditLog>> GetRecentFailedLoginsAsync(int userId, int minutes = 60);
    }
}
