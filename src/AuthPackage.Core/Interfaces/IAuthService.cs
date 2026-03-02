using AuthPackage.Core.DTOs;
using AuthPackage.Core.Entities;

namespace AuthPackage.Core.Interfaces;

public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
    Task LogoutAsync(string refreshToken);
    Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
    Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata);
}

public record RegisterRequest(
    string Identifier,
    string Password,
    string? FullName = null,
    string? Email = null,
    string? PhoneNumber = null,
    string? UserName = null);

public record LoginRequest(string Identifier, string Password);
public record RequestMetadata(string? IpAddress, string? UserAgent);

public class AuthResult
{
    public bool Success { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? ErrorMessage { get; set; }
    public UserDto? User { get; set; }
    public IEnumerable<string>? Roles { get; set; }
    public IEnumerable<string>? Permissions { get; set; }
}
