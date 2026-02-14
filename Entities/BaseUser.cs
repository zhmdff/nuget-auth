using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Entities
{
    /// <summary>
    /// Base user entity with common authentication fields
    /// </summary>
    public abstract class BaseUser
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(500)]
        public string PasswordHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        public bool IsActive { get; set; } = true;
        
        public DateTime? LastLoginAt { get; set; }
        
        public int FailedLoginAttempts { get; set; } = 0;
        
        public DateTime? LockoutEnd { get; set; }

        // Flexible login options
        [MaxLength(100)]
        public string? Email { get; set; }
        
        [MaxLength(50)]
        public string? Username { get; set; }
        
        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        // Navigation property
        public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    }

    /// <summary>
    /// User entity with additional user-specific fields
    /// </summary>
    public class User : BaseUser
    {
        public bool IsVerified { get; set; } = false;
        
        public bool IsBanned { get; set; } = false;
        
        [MaxLength(100)]
        public string? FullName { get; set; }
        
        public DateTime? EmailVerifiedAt { get; set; }
        
        public DateTime? PhoneVerifiedAt { get; set; }
    }

    /// <summary>
    /// Admin entity with admin-specific fields
    /// </summary>
    public class Admin : BaseUser
    {
        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;
        
        [MaxLength(50)]
        public string? Role { get; set; } = "Admin";
        
        public DateTime? LastPasswordChangeAt { get; set; }
    }
}
