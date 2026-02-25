using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Core.Entities;

public abstract class BaseAuthUser
{
    public int Id { get; set; }

    [Required]
    [MaxLength(500)]
    [System.Text.Json.Serialization.JsonIgnore]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public bool IsActive { get; set; } = true;
    
    public DateTime? LastLoginAt { get; set; }
    
    public int FailedLoginAttempts { get; set; } = 0;
    
    public DateTime? LockoutEnd { get; set; }

    [MaxLength(100)]
    public string? Email { get; set; }
    
    [MaxLength(50)]
    public string? Username { get; set; }
    
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [MaxLength(100)]
    public string? FullName { get; set; }

    [MaxLength(50)]
    public string Role { get; set; } = "User";

    public int AdminLevel { get; set; } = 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}

public class ApplicationUser : BaseAuthUser
{
}
