using Microsoft.Extensions.Options;
using OtpNet;

namespace Zhmdff.Auth;

public class MfaService<TUser> : IMfaService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly AuthServiceDependencies<TUser> _deps;
    private readonly IUserRepository<TUser> _userRepository;
    private readonly ITokenService<TUser> _tokenService;
    private readonly IUnitOfWork<TUser> _unitOfWork;
    private readonly IAuditLogger _auditLogger;
    private readonly JwtOptions _jwtOptions;
    private readonly AuthPackageOptions _options;

    public MfaService(
        AuthServiceDependencies<TUser> deps,
        ITokenService<TUser> tokenService)
    {
        _deps = deps;
        _userRepository = deps.UserRepository;
        _unitOfWork = deps.UnitOfWork;
        _auditLogger = deps.AuditLogger;
        _options = deps.Options.Value;

        _tokenService = tokenService;
        _jwtOptions = _options.Jwt;
    }

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new TwoFactorSetupResult { Success = false, ErrorMessage = "User not found" };

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        user.TwoFactorSecret = secretBase32;
        await _userRepository.UpdateAsync(user);
        await _unitOfWork.SaveChangesAsync();

        var issuer = _jwtOptions.Issuer ?? "Zhmdff.Auth";
        var account = user.Email ?? user.UserName ?? user.Id.ToString();
        var qrCodeUri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}?secret={secretBase32}&issuer={Uri.EscapeDataString(issuer)}";

        return new TwoFactorSetupResult { Success = true, SharedKey = secretBase32, QrCodeUri = qrCodeUri };
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "User not found" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };
        if (_deps.LockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };

        if (string.IsNullOrEmpty(user.TwoFactorSecret)) return new AuthResult { Success = false, ErrorMessage = "Two-factor authentication is not set up for this user" };

        var totp = new Totp(Base32Encoding.ToBytes(user.TwoFactorSecret));
        if (totp.VerifyTotp(code, out long _))
        {
            if (!user.TwoFactorEnabled)
            {
                user.TwoFactorEnabled = true;
                await _userRepository.UpdateAsync(user);
                await _unitOfWork.SaveChangesAsync();

                await _auditLogger.LogAsync(
                    "TwoFactorEnabled", 
                    true, 
                    "User", 
                    user.Id.ToString(), 
                    "User verified 2FA code for the first time", 
                    user.Id, 
                    metadata.IpAddress, 
                    metadata.UserAgent,
                    user.Email ?? user.UserName);
            }

            _deps.LockoutPolicy.ResetAttempts(user);
            return await _tokenService.ProcessLoginAsync(user, metadata, "TwoFactorLogin");
        }

        await _deps.RecordFailedAttemptAsync(user, metadata, user.Email ?? user.UserName, "Consecutive failed 2FA codes");
        return new AuthResult { Success = false, ErrorMessage = "Invalid 2FA code" };
    }
}