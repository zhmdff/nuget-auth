using System.Security.Claims;

namespace Zhmdff.Auth;

public class AccountServiceLoggingDecorator<TUser> : IAccountService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IAccountService<TUser> _inner;
    private readonly IAuditLogger _auditLogger;

    public AccountServiceLoggingDecorator(IAccountService<TUser> inner, IAuditLogger auditLogger)
    {
        _inner = inner;
        _auditLogger = auditLogger;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        var result = await _inner.RegisterAsync(request, metadata, caller);
        
        var details = new Dictionary<string, string?>
        {
            ["Email"] = request.Email,
            ["UserName"] = request.UserName,
            ["FullName"] = request.FullName
        };

        await _auditLogger.LogAsync(
            "UserRegistration", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            request.Identifier,
            details);

        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var result = await _inner.LoginAsync(request, metadata);
        
        await _auditLogger.LogAsync(
            "Login", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            request.Identifier);

        return HideUserUntilLoggedIn(result);
    }

    // LEAK PREVENTION: the inner services return User so the attempt is audited; the client gets it only after the last step.
    internal static AuthResult HideUserUntilLoggedIn(AuthResult result)
    {
        if (!result.Success || result.RequiresTwoFactor) result.User = null;
        return result;
    }

    public async Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        var result = await _inner.SocialLoginAsync(social, metadata, caller);

        var details = new Dictionary<string, string?>
        {
            ["Provider"] = social.Provider
        };

        await _auditLogger.LogAsync("SocialLogin", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent, social.Email, details);
        return HideUserUntilLoggedIn(result);
    }

    public async Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata)
    {
        var result = await _inner.LinkSocialAccountAsync(userId, social, metadata);

        var details = new Dictionary<string, string?>
        {
            ["Provider"] = social.Provider
        };

        await _auditLogger.LogAsync(
            "SocialAccountLinked",
            result.Success,
            "User",
            userId.ToString(),
            result.ErrorMessage,
            userId,
            metadata.IpAddress,
            metadata.UserAgent,
            social.Email,
            details);

        return result;
    }

    public async Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata)
    {
        var result = await _inner.ConfirmSocialLinkAsync(request, metadata);

        await _auditLogger.LogAsync(
            "SocialAccountLinkedAfterConfirmation",
            result.Success,
            "User",
            result.User?.Id.ToString(),
            result.ErrorMessage,
            result.User?.Id,
            metadata.IpAddress,
            metadata.UserAgent,
            result.User?.Email);

        return HideUserUntilLoggedIn(result);
    }

    public async Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata)
    {
        var result = await _inner.UnlinkSocialAccountAsync(userId, provider, metadata);

        var details = new Dictionary<string, string?>
        {
            ["Provider"] = provider
        };

        await _auditLogger.LogAsync(
            "SocialAccountUnlinked",
            result.Success,
            "User",
            userId.ToString(),
            result.ErrorMessage,
            userId,
            metadata.IpAddress,
            metadata.UserAgent,
            null,
            details);

        return result;
    }

    public async Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata)
    {
        var result = await _inner.UpdateProfileAsync(userId, request, metadata);
        
        var details = new Dictionary<string, string?>
        {
            ["HasFullName"] = (request.FullName != null).ToString(),
            ["HasPhoneNumber"] = (request.PhoneNumber != null).ToString(),
            ["HasProfilePhoto"] = (request.ProfilePhotoUrl != null).ToString()
        };

        await _auditLogger.LogAsync(
            "ProfileUpdate", 
            result.Success, 
            "User", 
            userId.ToString(), 
            result.ErrorMessage, 
            userId, 
            metadata.IpAddress, 
            metadata.UserAgent,
            null,
            details);

        return result;
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        var result = await _inner.ChangePasswordAsync(userId, currentPassword, newPassword, metadata);
        
        await _auditLogger.LogAsync(
            "PasswordChange", 
            result.Success, 
            "User", 
            userId.ToString(), 
            result.ErrorMessage, 
            userId, 
            metadata.IpAddress, 
            metadata.UserAgent);

        return result;
    }
}

public class TokenServiceLoggingDecorator<TUser> : ITokenService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly ITokenService<TUser> _inner;
    private readonly IAuditLogger _auditLogger;
    private readonly AuditOptions _options;

    public TokenServiceLoggingDecorator(ITokenService<TUser> inner, IAuditLogger auditLogger, AuditOptions options)
    {
        _options = options;
        _inner = inner;
        _auditLogger = auditLogger;
    }

    public async Task<AuthResult> ProcessLoginAsync(TUser user, RequestMetadata metadata, string actionType)
    {
        var result = await _inner.ProcessLoginAsync(user, metadata, actionType);
        
        await _auditLogger.LogAsync(
            actionType, 
            result.Success, 
            "User", 
            user.Id.ToString(), 
            result.ErrorMessage, 
            user.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            user.Email ?? user.UserName);

        return result;
    }

    public async Task<AuthResult> RefreshTokenAsync(string refreshTokenValue, RequestMetadata metadata)
    {
        var result = await _inner.RefreshTokenAsync(refreshTokenValue, metadata);
        if (result.Success && !_options.LogTokenRefresh) return result;

        await _auditLogger.LogAsync(
            "TokenRefresh", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent);

        return AccountServiceLoggingDecorator<TUser>.HideUserUntilLoggedIn(result);
    }

    public async Task<Guid?> LogoutAsync(string refreshTokenValue)
    {
        var userId = await _inner.LogoutAsync(refreshTokenValue);
        
        if (userId.HasValue)
        {
            await _auditLogger.LogAsync(
                "Logout", 
                true, 
                "User", 
                userId.Value.ToString(), 
                null, 
                userId.Value);
        }
        
        return userId;
    }

    public async Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
    {
        var result = await _inner.EmergencyLoginAsync(emergencyKey, metadata);

        await _auditLogger.LogAsync(
            "EmergencyAccessUsed",
            result.Success,
            "System",
            null,
            result.ErrorMessage,
            null,
            metadata.IpAddress,
            metadata.UserAgent);

        return result;
    }

    public Task<AuthResult> IssueTokenForUserAsync(TUser user, IEnumerable<System.Security.Claims.Claim>? additionalClaims = null, int? expiryMinutes = null)
        => _inner.IssueTokenForUserAsync(user, additionalClaims, expiryMinutes);

    public async Task<AuthResult> IssueDeviceTrustTokenAsync(TUser user, RequestMetadata metadata)
    {
        var result = await _inner.IssueDeviceTrustTokenAsync(user, metadata);

        await _auditLogger.LogAsync(
            "DeviceTrustIssued",
            result.Success,
            "User",
            user.Id.ToString(),
            result.ErrorMessage,
            user.Id,
            metadata.IpAddress,
            metadata.UserAgent);

        return result;
    }

    public async Task<AuthResult> RedeemDeviceTrustTokenAsync(string tokenValue, RequestMetadata metadata)
    {
        var result = await _inner.RedeemDeviceTrustTokenAsync(tokenValue, metadata);

        await _auditLogger.LogAsync(
            "DeviceLogin",
            result.Success,
            "User",
            result.User?.Id.ToString(),
            result.ErrorMessage,
            result.User?.Id,
            metadata.IpAddress,
            metadata.UserAgent);

        return AccountServiceLoggingDecorator<TUser>.HideUserUntilLoggedIn(result);
    }

    public Task ForgetDeviceTrustTokenAsync(string tokenValue)
        => _inner.ForgetDeviceTrustTokenAsync(tokenValue);

    public Task RevokeAllDeviceTrustTokensAsync(Guid userId)
        => _inner.RevokeAllDeviceTrustTokensAsync(userId);
}

public class MfaServiceLoggingDecorator<TUser> : IMfaService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IMfaService<TUser> _inner;
    private readonly IAuditLogger _auditLogger;

    public MfaServiceLoggingDecorator(IMfaService<TUser> inner, IAuditLogger auditLogger)
    {
        _inner = inner;
        _auditLogger = auditLogger;
    }

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        var result = await _inner.SetupTwoFactorAsync(userId, metadata);
        
        await _auditLogger.LogAsync(
            "TwoFactorSetupRequested", 
            result.Success, 
            "User", 
            userId.ToString(), 
            result.ErrorMessage, 
            userId, 
            metadata.IpAddress, 
            metadata.UserAgent);

        return result;
    }

    public async Task<AuthResult> DisableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var result = await _inner.DisableTwoFactorAsync(userId, code, metadata);
        await _auditLogger.LogAsync("TwoFactorDisabled", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> EnableTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var result = await _inner.EnableTwoFactorAsync(userId, code, metadata);

        await _auditLogger.LogAsync(
            "TwoFactorEnabled",
            result.Success,
            "User",
            userId.ToString(),
            result.ErrorMessage,
            userId,
            metadata.IpAddress,
            metadata.UserAgent);

        return result;
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(string mfaToken, string code, RequestMetadata metadata)
    {
        var result = await _inner.VerifyTwoFactorAsync(mfaToken, code, metadata);

        await _auditLogger.LogAsync(
            "TwoFactorVerify",
            result.Success,
            "User",
            result.User?.Id.ToString(),
            result.ErrorMessage,
            result.User?.Id,
            metadata.IpAddress,
            metadata.UserAgent);

        return AccountServiceLoggingDecorator<TUser>.HideUserUntilLoggedIn(result);
    }
}

public class ResetServiceLoggingDecorator<TUser> : IResetService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IResetService<TUser> _inner;
    private readonly IAuditLogger _auditLogger;

    public ResetServiceLoggingDecorator(IResetService<TUser> inner, IAuditLogger auditLogger)
    {
        _inner = inner;
        _auditLogger = auditLogger;
    }

    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        var result = await _inner.ForgotPasswordAsync(request, metadata);
        
        await _auditLogger.LogAsync(
            "ForgotPasswordRequested", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            request.Identifier);

        // LEAK PREVENTION: Never return User profile during forgot password request to anonymous callers.
        result.User = null; 

        return result;
    }

    public async Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata)
    {
        var result = await _inner.VerifyResetCodeAsync(request, metadata);
        
        await _auditLogger.LogAsync(
            "ResetCodeVerified", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            request.Identifier);

        // LEAK PREVENTION: Never return User profile during reset verification to anonymous callers.
        result.User = null;

        return result;
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        var result = await _inner.ResetPasswordAsync(request, metadata);
        
        await _auditLogger.LogAsync(
            "ResetPassword", 
            result.Success, 
            "User", 
            result.User?.Id.ToString(), 
            result.ErrorMessage, 
            result.User?.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            request.Identifier);

        // LEAK PREVENTION: Stripping User profile from the result.
        // If the client needs to login after reset, they should perform a standard login.
        result.User = null;

        return result;
    }

    public async Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata)
    {
        var result = await _inner.SendEmailConfirmationCodeAsync(userId, metadata);
        await _auditLogger.LogAsync("EmailConfirmationCodeSent", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var result = await _inner.ConfirmEmailAsync(userId, code, metadata);
        await _auditLogger.LogAsync("EmailConfirmed", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }
}
