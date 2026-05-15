

namespace Zhmdff.Auth;

/// <summary>
/// Strongly-typed DTO returned in auth responses.
/// Ensures sensitive fields (PasswordHash, TwoFactorSecret) are never exposed.
/// </summary>
public class UserDto
{
    public Guid Id { get; set; }
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FullName { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool EmailConfirmed { get; set; }
    public bool PhoneNumberConfirmed { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public List<SocialAccountDto> SocialAccounts { get; set; } = new();
    public List<string>? Roles { get; set; }

    /// <summary>
    /// Creates a UserDto from a BaseAuthUser entity.
    /// Custom TUser properties are intentionally excluded for security.
    /// Override IAuthService to include custom fields if needed.
    /// </summary>
    public static UserDto FromUser(BaseAuthUser user, IEnumerable<string>? roles = null)
    {
        return new UserDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            FullName = user.FullName,
            ProfilePhotoUrl = user.ProfilePhotoUrl,
            IsActive = user.IsActive,
            IsDeleted = user.IsDeleted,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt,
            EmailConfirmed = user.EmailConfirmed,
            PhoneNumberConfirmed = user.PhoneNumberConfirmed,
            TwoFactorEnabled = user.TwoFactorEnabled,
            LockoutEnd = user.LockoutEnd,
            SocialAccounts = user.SocialAccounts.Select(sa => new SocialAccountDto
            {
                Provider = sa.Provider,
                ProviderUserId = sa.ProviderUserId,
                Email = sa.Email,
                LinkedAt = sa.LinkedAt
            }).ToList(),
            Roles = roles?.ToList()
        };
    }
}

public class SocialAccountDto
{
    public string Provider { get; set; } = string.Empty;
    public string ProviderUserId { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateTime LinkedAt { get; set; }
}
