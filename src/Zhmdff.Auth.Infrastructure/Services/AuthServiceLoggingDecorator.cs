using System.Security.Claims;

namespace Zhmdff.Auth;

/// <summary>
/// This decorator is intended to be the single point of audit logging for the main IAuthService facade.
/// To avoid double logging, internal services should NOT be decorated if they are being used through this facade,
/// OR this facade should not be decorated if internal services already are.
/// Current architecture uses decorators on BOTH levels, which is redundant.
/// I am stripping this one down to be a pass-through to allow internal decorators to handle the specific logic.
/// </summary>
public class AuthServiceLoggingDecorator<TUser> : IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IAuthService<TUser> _inner;

    public AuthServiceLoggingDecorator(IAuthService<TUser> inner)
    {
        _inner = inner;
    }

    public Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
        => _inner.RegisterAsync(request, metadata, caller);

    public Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
        => _inner.LoginAsync(request, metadata);

    public Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null)
        => _inner.SocialLoginAsync(social, metadata, caller);

    public Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata)
        => _inner.LinkSocialAccountAsync(userId, social, metadata);

    public Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata)
        => _inner.ConfirmSocialLinkAsync(request, metadata);

    public Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata)
        => _inner.UnlinkSocialAccountAsync(userId, provider, metadata);

    public Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata)
        => _inner.RefreshTokenAsync(refreshToken, metadata);

    public Task<Guid?> LogoutAsync(string refreshToken)
        => _inner.LogoutAsync(refreshToken);

    public Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
        => _inner.ChangePasswordAsync(userId, currentPassword, newPassword, metadata);

    public Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
        => _inner.EmergencyLoginAsync(emergencyKey, metadata);

    public Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
        => _inner.ForgotPasswordAsync(request, metadata);

    public Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata)
        => _inner.VerifyResetCodeAsync(request, metadata);

    public Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
        => _inner.ResetPasswordAsync(request, metadata);

    public Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata)
        => _inner.SendEmailConfirmationCodeAsync(userId, metadata);

    public Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata)
        => _inner.ConfirmEmailAsync(userId, code, metadata);

    public Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
        => _inner.SetupTwoFactorAsync(userId, metadata);

    public Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
        => _inner.EnableTwoFactorAsync(userId, code, metadata);

    public Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
        => _inner.DisableTwoFactorAsync(userId, code, metadata);

    public Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata)
        => _inner.VerifyTwoFactorAsync(mfaToken, code, metadata);

    public Task<AuthResult> DeleteAccountAsync(Guid userId, AccountDeletionProof proof, RequestMetadata metadata)
        => _inner.DeleteAccountAsync(userId, proof, metadata);

    public Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata)
        => _inner.UpdateProfileAsync(userId, request, metadata);

    public Task<AuthResult> RedeemDeviceTrustTokenAsync(string deviceToken, RequestMetadata metadata)
        => _inner.RedeemDeviceTrustTokenAsync(deviceToken, metadata);

    public Task ForgetDeviceTrustTokenAsync(string deviceToken)
        => _inner.ForgetDeviceTrustTokenAsync(deviceToken);
}
