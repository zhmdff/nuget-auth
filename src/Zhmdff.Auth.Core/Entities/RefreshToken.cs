using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    [Required]
    [MaxLength(500)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? TokenFamily { get; set; }

    [MaxLength(500)]
    public string? ReplacedByToken { get; set; }

    /// <summary>Hash of the token this row was rotated into — lets a reuse within the
    /// grace window resolve to the current tip of the chain instead of being treated
    /// as a stolen-token breach. Null for non-rotation revokes (logout, bulk revoke).</summary>
    [MaxLength(500)]
    public string? ReplacedByTokenHash { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsRevoked { get; set; } = false;

    public DateTime? RevokedAt { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [MaxLength(512)]
    public string? UserAgent { get; set; }
}
