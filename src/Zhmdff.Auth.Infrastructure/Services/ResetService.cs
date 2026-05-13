using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class ResetService<TUser> : BaseAuthService<TUser>, IResetService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordResetOtpRepository _otpRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IMailSender _mailSender;
    private readonly PasswordResetOptions _resetOptions;
    private readonly PasswordOptions _passwordOptions;

    public ResetService(
        AuthServiceDependencies<TUser> deps,
        IEnumerable<IMailSender> mailSenders,
        ILogger<ResetService<TUser>> logger) : base(deps, logger)
    {
        _refreshTokenRepository = deps.RefreshTokenRepository;
        _otpRepository = deps.OtpRepository;
        _passwordHasher = deps.PasswordHasher;
        _mailSender = mailSenders.FirstOrDefault()!;
        _resetOptions = _options.PasswordReset;
        _passwordOptions = _options.Password;
    }

    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<ForgotPasswordRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        if (!_resetOptions.Enabled) return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        bool userExists = user != null && !user.IsDeleted && user.IsActive && !string.IsNullOrEmpty(user.Email);

        if (userExists && _options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user!)) userExists = false;

        string? logDetails = userExists ? "Password reset initiated." : "Password reset attempt for unknown or inactive user.";

        if (userExists)
        {
            await _otpRepository.InvalidateAllForUserAsync(user!.Id);
            var rawOtp = OtpHelper.GenerateOtp(6);
            var otpHash = OtpHelper.HashOtp(rawOtp, user.Id.ToString());

            var entry = new PasswordResetOtp
            {
                UserId = user.Id,
                OtpHash = otpHash,
                ExpiresAt = DateTime.UtcNow.AddMinutes(_resetOptions.OtpExpiryMinutes),
                IpAddress = metadata.IpAddress
            };

            await _otpRepository.CreateAsync(entry);
            await _unitOfWork.SaveChangesAsync();
            var html = BuildOtpEmail(rawOtp, _resetOptions.OtpExpiryMinutes);
            await _mailSender.SendAsync(user.Email!, "Your password reset code", html);
        }

        return new AuthResult { Success = true, ErrorMessage = logDetails, User = user != null ? UserDto.FromUser(user, null) : null };
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<ResetPasswordRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        if (!_resetOptions.Enabled) return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Invalid request" };

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return new AuthResult { Success = false, ErrorMessage = "Invalid request" };

        var entry = await _otpRepository.GetLatestValidByUserIdAsync(user.Id);
        if (entry == null || entry.OtpHash != OtpHelper.HashOtp(request.Otp, user.Id.ToString()))
        {
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired" };
        }

        var passwordError = PasswordValidator.Validate(request.NewPassword, _passwordOptions);
        if (passwordError != null) return new AuthResult { Success = false, ErrorMessage = passwordError };

        entry.IsUsed = true;
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.UpdateAsync(user);
            await _refreshTokenRepository.RevokeAllForUserAsync(user.Id, "PASSWORD_RESET");
            await _unitOfWork.SaveChangesAsync();
            await _eventHandler.OnPasswordChangedAsync(user);
            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
        }, ex => "Password reset failed: " + ex.Message);
    }

    private static string BuildOtpEmail(string otp, int expiryMinutes) => $"""
<!DOCTYPE html>
<html>
<body style="font-family:Arial,sans-serif;background:#f4f4f4;padding:40px 0">
<div style="max-width:480px;margin:auto;background:#fff;border-radius:8px;padding:32px;box-shadow:0 2px 8px rgba(0,0,0,.08)">
<h2 style="margin:0 0 8px">Password Reset</h2>
<p style="color:#555">Use the code below to reset your password. It expires in <strong>{expiryMinutes} minutes</strong>.</p>
<div style="text-align:center;background:#f0f4ff;border-radius:8px;padding:24px;margin:24px 0">
<span style="font-size:1.5rem;font-weight:700;letter-spacing:0.2rem;color:#3b5bdb">{otp}</span>
</div>
<p style="color:#888;font-size:0.85rem">If you did not request this, you can safely ignore this email.</p>
<hr style="border:none;border-top:1px solid #eee;margin:24px 0">
<small style="color:#aaa">&copy; {DateTime.UtcNow.Year} Zhmdff.Auth</small>
</div>
</body>
</html>
""";
}