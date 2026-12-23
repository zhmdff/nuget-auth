using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class AuthService<TUser> : IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IAccountService<TUser> _accountService;
    private readonly ITokenService<TUser> _tokenService;
    private readonly IMfaService<TUser> _mfaService;
    private readonly IResetService<TUser> _resetService;
    private readonly AccountDeletionService<TUser> _deletionService;
    private readonly EmailConfirmationOptions _emailConfirmation;

    public AuthService(
        IAccountService<TUser> accountService,
        ITokenService<TUser> tokenService,
        IMfaService<TUser> mfaService,
        IResetService<TUser> resetService,
        AccountDeletionService<TUser> deletionService,
        IOptions<AuthPackageOptions> options)
    {
        _accountService = accountService;
        _tokenService = tokenService;
        _mfaService = mfaService;
        _resetService = resetService;
        _deletionService = deletionService;
        _emailConfirmation = options.Value.EmailConfirmation;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        var result = await _accountService.RegisterAsync(request, metadata, caller);
        // The account exists either way: a failed email is logged, and the user can ask for another code.
        if (_emailConfirmation.Enabled && result.Success && !string.IsNullOrEmpty(result.User?.Email))
            await _resetService.SendEmailConfirmationCodeAsync(result.User.Id, metadata);
        return result;
    }

    public Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
        => _accountService.LoginAsync(request, metadata);

    public Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null)
        => _accountService.SocialLoginAsync(social, metadata, caller);

    public Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata)
        => _accountService.LinkSocialAccountAsync(userId, social, metadata);

    public Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata)
        => _accountService.ConfirmSocialLinkAsync(request, metadata);

    public Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata)
        => _accountService.UnlinkSocialAccountAsync(userId, provider, metadata);

    public Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata)
        => _tokenService.RefreshTokenAsync(refreshToken, metadata);

    public Task<Guid?> LogoutAsync(string refreshToken)
        => _tokenService.LogoutAsync(refreshToken);

    public Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
        => _resetService.ForgotPasswordAsync(request, metadata);

    public Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata)
        => _resetService.VerifyResetCodeAsync(request, metadata);

    public Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
        => _resetService.ResetPasswordAsync(request, metadata);

    public Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata)
        => _resetService.SendEmailConfirmationCodeAsync(userId, metadata);

    public Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata)
        => _resetService.ConfirmEmailAsync(userId, code, metadata);

    public Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
        => _mfaService.SetupTwoFactorAsync(userId, metadata);

    public Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
        => _mfaService.EnableTwoFactorAsync(userId, code, metadata);

    public Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
        => _mfaService.DisableTwoFactorAsync(userId, code, metadata);

    public Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata)
        => _mfaService.VerifyTwoFactorAsync(mfaToken, code, metadata);

    public Task<AuthResult> DeleteAccountAsync(Guid userId, AccountDeletionProof proof, RequestMetadata metadata)
        => _deletionService.DeleteAsync(userId, proof, metadata);

    public Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata)
        => _accountService.UpdateProfileAsync(userId, request, metadata);

    public Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
        => _accountService.ChangePasswordAsync(userId, currentPassword, newPassword, metadata);

    public Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
        => _tokenService.EmergencyLoginAsync(emergencyKey, metadata);

    public Task<AuthResult> RedeemDeviceTrustTokenAsync(string deviceToken, RequestMetadata metadata)
        => _tokenService.RedeemDeviceTrustTokenAsync(deviceToken, metadata);

    public Task ForgetDeviceTrustTokenAsync(string deviceToken)
        => _tokenService.ForgetDeviceTrustTokenAsync(deviceToken);
}