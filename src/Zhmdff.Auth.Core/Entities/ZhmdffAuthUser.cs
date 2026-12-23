using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

public abstract class BaseAuthUser
{
    public static readonly Guid EmergencyAccessUserId = new Guid("99999999-9999-9999-9999-999999999999");

    /// <summary>Stored in <see cref="PasswordHash"/> for users who only log in with a social provider. No password matches it.</summary>
    public const string NoPasswordHash = "!SOCIAL_LOGIN_NO_PASSWORD";

    /// <summary>Stored in <see cref="PasswordHash"/> after the user deleted the account. No password matches it.</summary>
    public const string DeletedPasswordHash = "!DELETED";

    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(500)]
    [System.Text.Json.Serialization.JsonIgnore]
    public string PasswordHash { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPassword => !string.IsNullOrEmpty(PasswordHash) && !PasswordHash.StartsWith('!');

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; } = false;

    public DateTime? LastLoginAt { get; set; }

    public int FailedLoginAttempts { get; set; } = 0;

    public DateTime? LockoutEnd { get; set; }

    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(256)]
    public string? NormalizedEmail { get; set; }

    [MaxLength(256)]
    public string? UserName { get; set; }

    [MaxLength(256)]
    public string? NormalizedUserName { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [MaxLength(25)]
    public string? NormalizedPhoneNumber { get; set; }

    [MaxLength(100)]
    public string? FullName { get; set; }

    [MaxLength(500)]
    public string? ProfilePhotoUrl { get; set; }

    // Verification flags
    public bool EmailConfirmed { get; set; } = false;
    public bool PhoneNumberConfirmed { get; set; } = false;

    // 2FA
    public bool TwoFactorEnabled { get; set; } = false;

    [MaxLength(256)]
    [System.Text.Json.Serialization.JsonIgnore]
    public string? TwoFactorSecret { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public virtual ICollection<UserSocialAccount> SocialAccounts { get; set; } = new List<UserSocialAccount>();

    [System.Text.Json.Serialization.JsonIgnore]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    [System.Text.Json.Serialization.JsonIgnore]
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class ZhmdffAuthUser : BaseAuthUser
{
}
