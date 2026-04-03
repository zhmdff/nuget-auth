

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Zhmdff.Auth;

public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
    Task LogoutAsync(string refreshToken);
    Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
    Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata);
    Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata);
    Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata);
    Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
}

public class TwoFactorSetupResult
{
    public bool Success { get; set; }
    public string? SharedKey { get; set; }
    public string? QrCodeUri { get; set; }
    public string? ErrorMessage { get; set; }
}

public record RequestMetadata(string? IpAddress, string? UserAgent);

public class AuthResult
{
    public bool Success { get; set; }
    public bool RequiresTwoFactor { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? ErrorMessage { get; set; }
    public UserDto? User { get; set; }
    public IEnumerable<string>? Roles { get; set; }
    public IEnumerable<string>? Permissions { get; set; }
}
