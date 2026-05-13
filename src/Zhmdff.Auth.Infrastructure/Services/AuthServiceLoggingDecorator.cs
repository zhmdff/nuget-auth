using System.Security.Claims;

namespace Zhmdff.Auth;

public class AuthServiceLoggingDecorator<TUser> : IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IAuthService<TUser> _inner;
    private readonly IAuditLogger _auditLogger;

    public AuthServiceLoggingDecorator(IAuthService<TUser> inner, IAuditLogger auditLogger)
    {
        _inner = inner;
        _auditLogger = auditLogger;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        var result = await _inner.RegisterAsync(request, metadata, caller);
        await _auditLogger.LogAsync("UserRegistration", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var result = await _inner.LoginAsync(request, metadata);
        await _auditLogger.LogAsync("Login", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata)
    {
        var result = await _inner.SocialLoginAsync(provider, providerUserId, email, fullName, metadata);
        await _auditLogger.LogAsync("SocialLogin", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata)
    {
        var result = await _inner.RefreshTokenAsync(refreshToken, metadata);
        await _auditLogger.LogAsync("TokenRefresh", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        var result = await _inner.ChangePasswordAsync(userId, currentPassword, newPassword, metadata);
        await _auditLogger.LogAsync("PasswordChange", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
    {
        var result = await _inner.EmergencyLoginAsync(emergencyKey, metadata);
        await _auditLogger.LogAsync("EmergencyAccessUsed", result.Success, "System", null, result.ErrorMessage, null, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task LogoutAsync(string refreshToken)
    {
        await _inner.LogoutAsync(refreshToken);
    }
    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        var result = await _inner.ForgotPasswordAsync(request, metadata);
        // Use signaled log details from inner service
        await _auditLogger.LogAsync("ForgotPassword", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        var result = await _inner.ResetPasswordAsync(request, metadata);
        await _auditLogger.LogAsync("ResetPassword", result.Success, "User", null, result.ErrorMessage, null, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        var result = await _inner.SetupTwoFactorAsync(userId, metadata);
        await _auditLogger.LogAsync("TwoFactorSetup", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var result = await _inner.VerifyTwoFactorAsync(userId, code, metadata);
        await _auditLogger.LogAsync("TwoFactorVerify", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata)
    {
        var result = await _inner.UpdateProfileAsync(userId, request, metadata);
        await _auditLogger.LogAsync("ProfileUpdate", result.Success, "User", userId.ToString(), result.ErrorMessage, userId, metadata.IpAddress, metadata.UserAgent);
        return result;
    }
}
