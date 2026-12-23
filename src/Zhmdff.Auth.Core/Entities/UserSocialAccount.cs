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

    /// <summary>The provider's refresh token, encrypted. Kept for Apple only, whose tokens must be revoked when the account is deleted.</summary>
    [MaxLength(2048)]
    public string? ProviderRefreshToken { get; set; }

    /// <summary>The client ID the refresh token was issued to. Apple accepts the token only together with it.</summary>
    [MaxLength(256)]
    public string? ProviderClientId { get; set; }

    public virtual BaseAuthUser User { get; set; } = null!;
}
