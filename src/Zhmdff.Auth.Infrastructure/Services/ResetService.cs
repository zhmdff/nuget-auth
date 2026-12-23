using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class ResetService<TUser> : BaseAuthService<TUser>, IResetService<TUser> where TUser : BaseAuthUser, new()
{
    private const int MaxCodesPerDay = 5;
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(10);

    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordResetOtpRepository _otpRepository;
    private readonly IMailSender _mailSender;
    private readonly PasswordResetOptions _resetOptions;
    private readonly ITokenService<TUser> _tokenService;
    private readonly IAuthEmailTemplates _templates;

    public ResetService(
        AuthServiceDependencies<TUser> deps,
        IEnumerable<IMailSender> mailSenders,
        ILogger<ResetService<TUser>> logger,
        ITokenService<TUser> tokenService,
        IAuthEmailTemplates templates) : base(deps, logger)
    {
        _refreshTokenRepository = deps.RefreshTokenRepository;
        _otpRepository = deps.OtpRepository;
        _mailSender = mailSenders.FirstOrDefault()!;
        _resetOptions = _options.PasswordReset;
        _tokenService = tokenService;
        _templates = templates;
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

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user))
        {
            return new AuthResult { Success = true, ErrorMessage = successMessage };
        }

        // Too many codes or too soon: same answer, so the client learns nothing about the account.
        var code = await CreateCodeAsync(user, OtpPurpose.PasswordReset, metadata);
        if (code != null)
        {
            var mail = _templates.PasswordReset(user, code, _resetOptions.OtpExpiryMinutes);
            await _mailSender.SendAsync(user.Email!, mail.Subject, mail.HtmlBody);
        }

        return new AuthResult { Success = true, ErrorMessage = successMessage, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> SendEmailConfirmationCodeAsync(Guid userId, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (!_options.EmailConfirmation.Enabled || user == null || user.IsDeleted || !user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "Invalid request." };
        if (string.IsNullOrEmpty(user.Email)) return new AuthResult { Success = false, ErrorMessage = "The account has no email." };
        if (user.EmailConfirmed) return new AuthResult { Success = false, ErrorMessage = "The email is already confirmed." };

        var code = await CreateCodeAsync(user, OtpPurpose.EmailConfirmation, metadata);
        if (code == null) return new AuthResult { Success = false, ErrorMessage = "A code was sent recently. Try again later." };

        try
        {
            // Registration waits for this, so a mail server that hangs must not hold it up.
            var mail = _templates.EmailConfirmation(user, code, _resetOptions.OtpExpiryMinutes);
            await _mailSender.SendAsync(user.Email, mail.Subject, mail.HtmlBody).WaitAsync(MailTimeout);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not send the email confirmation code to user {UserId}", user.Id);
            return new AuthResult { Success = false, ErrorMessage = "The email could not be sent. Try again later." };
        }

        return new AuthResult { Success = true };
    }

    public async Task<AuthResult> ConfirmEmailAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (!_options.EmailConfirmation.Enabled || user == null || user.IsDeleted || !user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "Invalid request." };
        if (user.EmailConfirmed) return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };

        var entry = await CheckCodeAsync(user, code, OtpPurpose.EmailConfirmation);
        if (entry == null) return new AuthResult { Success = false, ErrorMessage = "The code is invalid or has expired." };

        entry.IsUsed = true;
        user.EmailConfirmed = true;
        await _unitOfWork.SaveChangesAsync();
        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<VerifyResetCodeRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null || user.IsDeleted || !user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "Invalid request." };

        if (await CheckCodeAsync(user, request.Otp, OtpPurpose.PasswordReset) == null)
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

        var entry = await CheckCodeAsync(user, request.Otp, OtpPurpose.PasswordReset);
        if (entry == null)
        {
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired", User = UserDto.FromUser(user, null) };
        }

        var passwordResult = ValidatePasswordStrength(request.NewPassword);
        passwordResult.User = UserDto.FromUser(user, null);
        if (!passwordResult.Success) return passwordResult;

        // Check password history
        var historyCheck = await EnforcePasswordHistoryAsync(user.Id, request.NewPassword);
        historyCheck.User = passwordResult.User;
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
        }, _ => "Password reset failed");
    }

    /// <summary>Saves a new code and returns it, or null when the last one is too recent or the daily limit is reached.</summary>
    private async Task<string?> CreateCodeAsync(TUser user, OtpPurpose purpose, RequestMetadata metadata)
    {
        // Every new code brings fresh attempts, so the number of codes needs a limit too.
        if (await _otpRepository.CountCreatedSinceAsync(user.Id, purpose, DateTime.UtcNow.AddDays(-1)) >= MaxCodesPerDay) return null;

        var last = await _otpRepository.GetLatestValidByUserIdAsync(user.Id, purpose);
        if (last != null && (DateTime.UtcNow - last.CreatedAt).TotalSeconds < _resetOptions.ResendCooldownSeconds) return null;

        await _otpRepository.InvalidateAllForUserAsync(user.Id, purpose);

        var code = OtpHelper.GenerateOtp(6);
        await _otpRepository.CreateAsync(new PasswordResetOtp
        {
            UserId = user.Id,
            Purpose = purpose,
            OtpHash = HashCode(user, code, purpose),
            ExpiresAt = DateTime.UtcNow.AddMinutes(_resetOptions.OtpExpiryMinutes),
            IpAddress = metadata.IpAddress
        });
        await _unitOfWork.SaveChangesAsync();
        return code;
    }

    // A confirmation code proves one address, so it must stop working if the user's email changes.
    private static string HashCode(TUser user, string code, OtpPurpose purpose) =>
        OtpHelper.HashOtp(code, purpose == OtpPurpose.EmailConfirmation ? $"{user.Id}:{user.NormalizedEmail}" : user.Id.ToString());

    /// <summary>The user's current OTP if <paramref name="code"/> matches it, otherwise null. Wrong codes use up an attempt.</summary>
    private async Task<PasswordResetOtp?> CheckCodeAsync(TUser user, string? code, OtpPurpose purpose)
    {
        if (string.IsNullOrEmpty(code)) return null;
        var entry = await _otpRepository.GetLatestValidByUserIdAsync(user.Id, purpose);
        if (entry == null) return null;

        // Counted before comparing: parallel guesses would otherwise all see the same free attempt.
        if (!await _otpRepository.TryUseAttemptAsync(entry.Id, _resetOptions.MaxOtpVerifyAttempts)) return null;

        var expected = Encoding.UTF8.GetBytes(entry.OtpHash);
        var actual = Encoding.UTF8.GetBytes(HashCode(user, code, purpose));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return null;

        // The same code is checked again by /reset-password, possibly several times if the new password is refused.
        await _otpRepository.ReleaseAttemptAsync(entry.Id);
        return entry;
    }
}
