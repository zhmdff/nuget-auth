using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class ResetService<TUser> : BaseAuthService<TUser>, IResetService<TUser> where TUser : BaseAuthUser, new()
{
    private const int MaxCodesPerDay = 5;

    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordResetOtpRepository _otpRepository;
    private readonly IMailSender _mailSender;
    private readonly PasswordResetOptions _resetOptions;
    private readonly ITokenService<TUser> _tokenService;

    public ResetService(
        AuthServiceDependencies<TUser> deps,
        IEnumerable<IMailSender> mailSenders,
        ILogger<ResetService<TUser>> logger,
        ITokenService<TUser> tokenService) : base(deps, logger)
    {
        _refreshTokenRepository = deps.RefreshTokenRepository;
        _otpRepository = deps.OtpRepository;
        _mailSender = mailSenders.FirstOrDefault()!;
        _resetOptions = _options.PasswordReset;
        _tokenService = tokenService;
    }

    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<ForgotPasswordRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        if (!_resetOptions.Enabled) return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        
        // GENERIC MESSAGE PREVENTION: We return the same success message regardless of whether the user exists,
        // is deleted, is inactive, or is social, to prevent email enumeration and provider discovery.
        const string successMessage = "If an account is associated with this email, you will receive password reset instructions shortly.";

        if (user == null || user.IsDeleted || !user.IsActive || string.IsNullOrEmpty(user.Email))
        {
            return new AuthResult { Success = true, ErrorMessage = successMessage };
        }

        // If social-only user (no password set), we don't send a code, but we return the same success message to prevent leak.
        if (user.SocialAccounts.Any() && (string.IsNullOrEmpty(user.PasswordHash) || user.PasswordHash == "!SOCIAL_LOGIN_NO_PASSWORD"))
        {
            // Optional: Send an email telling them they should use their social provider.
            // But for now, just return generic success.
            return new AuthResult { Success = true, ErrorMessage = successMessage, User = UserDto.FromUser(user, null) };
        }

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user))
        {
            return new AuthResult { Success = true, ErrorMessage = successMessage };
        }

        // Every new code brings fresh attempts, so the number of codes needs a limit too.
        if (await _otpRepository.CountCreatedSinceAsync(user.Id, DateTime.UtcNow.AddDays(-1)) >= MaxCodesPerDay)
            return new AuthResult { Success = true, ErrorMessage = successMessage, User = UserDto.FromUser(user, null) };

        await _otpRepository.InvalidateAllForUserAsync(user.Id);
        
        // Check for recent active OTP to enforce cooldown
        var lastOtp = await _otpRepository.GetLatestValidByUserIdAsync(user.Id);
        if (lastOtp != null)
        {
            var elapsed = DateTime.UtcNow - lastOtp.CreatedAt;
            if (elapsed.TotalSeconds < _resetOptions.ResendCooldownSeconds)
            {
                // Cooldown: Still return success message to the client, but don't send a new email yet.
                // Or we can return an error if we want the user to know they are spamming, 
                // but that also confirms the email exists.
                return new AuthResult { Success = true, ErrorMessage = successMessage, User = UserDto.FromUser(user, null) };
            }
            lastOtp.IsUsed = true;
            await _unitOfWork.SaveChangesAsync();
        }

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

        return new AuthResult { Success = true, ErrorMessage = successMessage, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<VerifyResetCodeRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null || user.IsDeleted || !user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "Invalid request." };

        if (await CheckCodeAsync(user, request.Otp) == null)
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired.", User = UserDto.FromUser(user, null) };

        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<ResetPasswordRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        if (!_resetOptions.Enabled) return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Invalid request" };

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return new AuthResult { Success = false, ErrorMessage = "Invalid request" };

        var entry = await CheckCodeAsync(user, request.Otp);
        if (entry == null)
        {
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired", User = UserDto.FromUser(user, null) };
        }

        var passwordResult = ValidatePasswordStrength(request.NewPassword);
        if (!passwordResult.Success) return passwordResult;

        // Check password history
        var historyCheck = await EnforcePasswordHistoryAsync(user.Id, request.NewPassword);
        if (!historyCheck.Success) return historyCheck;

        entry.IsUsed = true;
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.UpdateAsync(user);

            // Record to history
            await AddToPasswordHistoryAsync(user.Id, user.PasswordHash);

            await _refreshTokenRepository.RevokeAllForUserAsync(user.Id, "PASSWORD_RESET");
            await _tokenService.RevokeAllDeviceTrustTokensAsync(user.Id);
            await _unitOfWork.SaveChangesAsync();
            await _eventHandler.OnPasswordChangedAsync(user);
            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
        }, ex => "Password reset failed: " + ex.Message);
    }

    /// <summary>The user's current OTP if <paramref name="code"/> matches it, otherwise null. Wrong codes use up an attempt.</summary>
    private async Task<PasswordResetOtp?> CheckCodeAsync(TUser user, string code)
    {
        var entry = await _otpRepository.GetLatestValidByUserIdAsync(user.Id);
        if (entry == null) return null;

        // Counted before comparing: parallel guesses would otherwise all see the same free attempt.
        if (!await _otpRepository.TryUseAttemptAsync(entry.Id, _resetOptions.MaxOtpVerifyAttempts)) return null;

        var expected = Encoding.UTF8.GetBytes(entry.OtpHash);
        var actual = Encoding.UTF8.GetBytes(OtpHelper.HashOtp(code, user.Id.ToString()));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return null;

        // The same code is checked again by /reset-password, possibly several times if the new password is refused.
        await _otpRepository.ReleaseAttemptAsync(entry.Id);
        return entry;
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