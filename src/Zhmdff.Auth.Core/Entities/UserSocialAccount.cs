using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

public class UserSocialAccount
{
    public Guid Id { get; set; }
    
    public Guid UserId { get; set; }
    
    [Required]
    [MaxLength(50)]
    public string Provider { get; set; } = string.Empty; // Google, GitHub, etc.
    
    [Required]
    [MaxLength(256)]
    public string ProviderUserId { get; set; } = string.Empty;
    
    [MaxLength(256)]
    public string? Email { get; set; }
    
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;

    public virtual BaseAuthUser User { get; set; } = null!;
}
