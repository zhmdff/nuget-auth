using System.Security.Claims;

namespace Zhmdff.Auth;

public interface IAccountService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null);
    Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata);
    Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata);
    Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata);
    Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata);
    Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
}

public interface ITokenService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> ProcessLoginAsync(TUser user, RequestMetadata metadata, string actionType);
    Task<AuthResult> RefreshTokenAsync(string refreshTokenValue, RequestMetadata metadata);
    /// <summary>Revokes the session and returns the userId of the session owner, or null if the token was not found.</summary>
    Task<Guid?> LogoutAsync(string refreshTokenValue);
    Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
    /// <summary>
    /// Issues a short-lived access-only token for an already-authenticated user.
    /// No refresh token is issued. Intended for terminal PIN sessions and similar flows
    /// where the caller has independently verified identity.
    /// </summary>
    Task<AuthResult> IssueTokenForUserAsync(TUser user, IEnumerable<Claim>? additionalClaims = null, int? expiryMinutes = null);
    /// <summary>Issues a new device trust token for an already-authenticated user (called after a
    /// successful login with RememberDevice=true). Survives normal logout; revoked by password change.</summary>
    Task<AuthResult> IssueDeviceTrustTokenAsync(TUser user, RequestMetadata metadata);
    /// <summary>Redeems a device trust token for a fresh full login (new access token + new session
    /// refresh token), rotating the device trust token itself in the process.</summary>
    Task<AuthResult> RedeemDeviceTrustTokenAsync(string tokenValue, RequestMetadata metadata);
    /// <summary>Revokes a single device trust token (explicit "forget this device"). No-op if already gone.</summary>
    Task ForgetDeviceTrustTokenAsync(string tokenValue);
    /// <summary>Revokes every device trust token for a user — called on password change/reset.</summary>
    Task RevokeAllDeviceTrustTokensAsync(Guid userId);
}

public interface IMfaService<TUser> where TUser : BaseAuthUser, new()
{
    Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata);
    Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
    Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata);
    Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata);
}

public interface IResetService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata);
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata);
    Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata);
}
