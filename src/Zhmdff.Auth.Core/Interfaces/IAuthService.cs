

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
    /// <summary>Only pass data that the server checked with the provider itself, never values sent by a client.</summary>
    Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    /// <summary>Only pass data that the server checked with the provider itself, never values sent by a client.</summary>
    Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata);
    Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata);
    Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata);
    Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata);
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata);
    /// <summary>Emails a code to the logged-in user. Limited to 5 codes a day.</summary>
    Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata);
    /// <summary>Sets EmailConfirmed after a correct code. The new state is in access tokens issued from then on.</summary>
    Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata);
    Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata);
    /// <summary>Turns 2FA on for a logged-in user, after a correct code for the secret from SetupTwoFactorAsync.</summary>
    Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
    /// <summary>Turns 2FA off with a code from the user's app. An admin can do it without a code for a user who lost their phone.</summary>
    Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
    /// <summary>Finishes a login that answered RequiresTwoFactor. The token proves the first step was passed.</summary>
    Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata);
    /// <summary>
    /// Deletes the user's personal data for good, at their own request. The row stays, without personal data.
    /// Then calls <see cref="IAuthEventHandler.OnUserDeletedAsync"/>.
    /// </summary>
    Task<AuthResult> DeleteAccountAsync(Guid userId, AccountDeletionProof proof, RequestMetadata metadata);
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
    /// <summary>With RequiresTwoFactor: send it back with the 2FA code to finish the login.</summary>
    public string? MfaToken { get; set; }
    public bool LinkRequired { get; set; }
    /// <summary>With LinkRequired: send it back with the account's password to link the social login.</summary>
    public string? LinkToken { get; set; }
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
