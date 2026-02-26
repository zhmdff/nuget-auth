using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Core.Entities;

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? UserId { get; set; }

    [Required]
    [MaxLength(100)]
    public string ActionType { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EntityName { get; set; }

    [MaxLength(256)]
    public string? EntityId { get; set; }

    [MaxLength(45)]
    public string? IPAddress { get; set; }

    [MaxLength(512)]
    public string? UserAgent { get; set; }

    public bool IsSuccess { get; set; } = true;

    [MaxLength(1000)]
    public string? FailureReason { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
