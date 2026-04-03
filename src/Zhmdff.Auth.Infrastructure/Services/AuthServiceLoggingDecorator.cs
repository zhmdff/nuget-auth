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
        await _auditLogger.LogAsync("Register", result.Success, "User", result.User?.Id.ToString(), result.ErrorMessage, result.User?.Id, metadata.IpAddress, metadata.UserAgent);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var result = await _inner.LoginAsync(request, metadata);
        // Login already logs in the inner service, but the decorator ensures it's always logged if we were to remove it from inner.
        // For now, I'll just follow the pattern.
        return result;
    }

    public async Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata)
    {
        return await _inner.SocialLoginAsync(provider, providerUserId, email, fullName, metadata);
    }

    public async Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata)
    {
        return await _inner.RefreshTokenAsync(refreshToken, metadata);
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        return await _inner.ChangePasswordAsync(userId, currentPassword, newPassword, metadata);
    }

    public async Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
    {
        return await _inner.EmergencyLoginAsync(emergencyKey, metadata);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        await _inner.LogoutAsync(refreshToken);
    }

    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        return await _inner.ForgotPasswordAsync(request, metadata);
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        return await _inner.ResetPasswordAsync(request, metadata);
    }

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        return await _inner.SetupTwoFactorAsync(userId, metadata);
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        return await _inner.VerifyTwoFactorAsync(userId, code, metadata);
    }
}
