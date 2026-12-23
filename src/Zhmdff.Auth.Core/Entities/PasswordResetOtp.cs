using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

/// <summary>What an emailed code may be used for. Stored as a number: never change existing values.</summary>
public enum OtpPurpose
{
    PasswordReset = 0,
    EmailConfirmation = 1
}

/// <summary>
/// Stores a single emailed code: for a password reset or, despite the name, for an email confirmation.
/// The raw OTP is never persisted — only its SHA-256 hash.
/// </summary>
public class PasswordResetOtp
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public OtpPurpose Purpose { get; set; } = OtpPurpose.PasswordReset;

    /// <summary>SHA-256 hex hash of the raw 6-digit OTP.</summary>
    [Required]
    [MaxLength(64)]
    public string OtpHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    /// <summary>True once successfully used or explicitly invalidated.</summary>
    public bool IsUsed { get; set; } = false;

    /// <summary>Number of failed checks against this OTP. Changed in the database only; see IPasswordResetOtpRepository.TryUseAttemptAsync.</summary>
    public int AttemptCount { get; set; } = 0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(45)]
    public string? IpAddress { get; set; }
}
