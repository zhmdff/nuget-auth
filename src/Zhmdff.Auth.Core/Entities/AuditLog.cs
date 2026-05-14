using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The authenticated user who performed (or attempted) the action. Null for unauthenticated attempts.</summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// The raw identifier (email, username, phone) supplied during login/reset attempts.
    /// Captured even when authentication fails and UserId cannot be resolved.
    /// </summary>
    [MaxLength(256)]
    public string? Identifier { get; set; }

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

    /// <summary>
    /// JSON-serialized dictionary of additional contextual data.
    /// Examples: role name on assignment, changed fields on profile update, social provider name, lockout details.
    /// </summary>
    [MaxLength(2000)]
    public string? AdditionalData { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

