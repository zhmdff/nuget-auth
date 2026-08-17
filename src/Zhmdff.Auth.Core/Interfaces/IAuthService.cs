

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Zhmdff.Auth;

public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
    /// <summary>Revokes the session and returns the userId of the session owner, or null if the token was not found.</summary>
    Task<Guid?> LogoutAsync(string refreshToken);
    Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
    Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    Task<AuthResult> LinkSocialAccountAsync(Guid userId, string provider, string providerUserId, string? email, RequestMetadata metadata);
    Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata);
    Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata);
    Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata);
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata);
    Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata);
    Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
    Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata);
    Task<AuthResult> RedeemDeviceTrustTokenAsync(string deviceToken, RequestMetadata metadata);
    Task ForgetDeviceTrustTokenAsync(string deviceToken);
}

public class TwoFactorSetupResult : Result
{
    public string? SharedKey { get; set; }
    public string? QrCodeUri { get; set; }
}

public record RequestMetadata(string? IpAddress, string? UserAgent);

public class AuthResult : Result
{
    public bool RequiresTwoFactor { get; set; }
    public bool LinkRequired { get; set; }
    public string? Email { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? DeviceToken { get; set; }
    public UserDto? User { get; set; }
    public IEnumerable<string>? Roles { get; set; }
    public IEnumerable<string>? Permissions { get; set; }
    public IDictionary<string, string[]>? Errors { get; set; }

    /// <summary>Set when ErrorMessage is a lockout failure — lets consumers localize the message and render a countdown instead of parsing English text.</summary>
    public DateTime? LockoutEnd { get; set; }
}
