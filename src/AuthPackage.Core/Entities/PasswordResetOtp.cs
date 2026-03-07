using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Core.Entities;

/// <summary>
/// Stores a single password-reset OTP request.
/// The raw OTP is never persisted — only its SHA-256 hash.
/// </summary>
public class PasswordResetOtp
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    /// <summary>SHA-256 hex hash of the raw 6-digit OTP.</summary>
    [Required]
    [MaxLength(64)]
    public string OtpHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    /// <summary>True once successfully used or explicitly invalidated.</summary>
    public bool IsUsed { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(45)]
    public string? IpAddress { get; set; }
}
