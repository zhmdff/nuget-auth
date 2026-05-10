using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using System.Collections.Generic;
using OtpNet;

namespace Zhmdff.Auth;

public class AuthService<TUser> : IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IUserRepository<TUser> _userRepository;
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITokenGenerator _tokenGenerator;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILockoutPolicy _lockoutPolicy;
    private readonly IAuditLogger _auditLogger;
    private readonly IAuthEventHandler _eventHandler;
    private readonly IPermissionResolver _permissionResolver;
    private readonly IUserClaimsEnricher _claimsEnricher;
    private readonly IPasswordResetOtpRepository _otpRepository;
    private readonly IMailSender _mailSender;
    private readonly AuthDbContext<TUser> _context;
    private readonly AuthPackageOptions _options;
    private readonly Microsoft.Extensions.Caching.Memory.IMemoryCache _cache;

    public AuthService(
        IUserRepository<TUser> userRepository,
        IRefreshTokenRepository tokenRepository,
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        ITokenGenerator tokenGenerator,
        IPasswordHasher passwordHasher,
        ILockoutPolicy lockoutPolicy,
        IAuditLogger auditLogger,
        IAuthEventHandler eventHandler,
        IPermissionResolver permissionResolver,
        IUserClaimsEnricher claimsEnricher,
        AuthDbContext<TUser> context,
        IOptions<AuthPackageOptions> options,
        Microsoft.Extensions.Caching.Memory.IMemoryCache cache,
        IEnumerable<IPasswordResetOtpRepository> otpRepositories,
        IEnumerable<IMailSender> mailSenders)
    {
        _userRepository = userRepository;
        _tokenRepository = tokenRepository;
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _tokenGenerator = tokenGenerator;
        _passwordHasher = passwordHasher;
        _lockoutPolicy = lockoutPolicy;
        _auditLogger = auditLogger;
        _eventHandler = eventHandler;
        _permissionResolver = permissionResolver;
        _claimsEnricher = claimsEnricher;
        _otpRepository = otpRepositories.FirstOrDefault()!;
        _mailSender = mailSenders.FirstOrDefault()!;
        _context = context;
        _options = options.Value;
        _cache = cache;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        // 1. Enforce Auth Preset Policies
        if (_options.Preset == AuthPreset.Solo)
        {
            return new AuthResult { Success = false, ErrorMessage = "Registration is disabled in Solo mode." };
        }

        if (_options.Preset == AuthPreset.Restricted)
        {
            if (caller?.Identity?.IsAuthenticated != true || !caller.IsInRole(SuperAdminOptions.RoleName))
            {
                return new AuthResult { Success = false, ErrorMessage = "Only SuperAdmins can register new users in Restricted mode." };
            }
        }

        // Legacy toggle support (backward compatibility)
        if (!_options.Register.AllowAnonymous && _options.Preset == AuthPreset.Public)
        {
            if (caller?.Identity?.IsAuthenticated != true || !caller.IsInRole(SuperAdminOptions.RoleName))
            {
                return new AuthResult { Success = false, ErrorMessage = "Only SuperAdmins can register new users." };
            }
        }

        // Validate input
        var validationErrors = InputValidator.Validate(request);
        if (validationErrors != null)
        {
            var msg = string.Join(", ", validationErrors.Values.SelectMany(v => v));
            return new AuthResult { Success = false, ErrorMessage = msg };
        }

        // Determine identifiers
        string? email = request.Email;
        string? userName = request.UserName;
        string? phone = request.PhoneNumber;

        // If only Identifier is provided, auto-detect type
        if (email == null && userName == null && phone == null && !string.IsNullOrEmpty(request.Identifier))
        {
            if (request.Identifier.Contains('@'))
                email = request.Identifier;
            else if (IdentifierHelper.IsPhoneNumber(request.Identifier))
                phone = request.Identifier;
            else
                userName = request.Identifier;
        }

        // Validate password strength
        var passwordError = PasswordValidator.Validate(request.Password, _options.Password);
        if (passwordError != null)
        {
            await _auditLogger.LogAsync("UserRegistration", false, "User",
                null, passwordError, null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = passwordError };
        }

        // Check for existing user
        var existing = await _userRepository.GetByIdentifierAsync(
            email ?? userName ?? phone ?? request.Identifier ?? "");
        if (existing != null)
        {
            await _auditLogger.LogAsync("UserRegistration", false, "User",
                null, "User already exists", null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "User already exists" };
        }

        var user = new TUser
        {
            Email = email,
            NormalizedEmail = email?.Trim().ToUpperInvariant(),
            UserName = userName,
            NormalizedUserName = userName?.Trim().ToUpperInvariant(),
            PhoneNumber = phone,
            NormalizedPhoneNumber = phone != null ? IdentifierHelper.NormalizePhone(phone) : null,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            FullName = request.FullName,
            ProfilePhotoUrl = request.ProfilePhotoUrl,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _userRepository.CreateAsync(user);

            await _auditLogger.LogAsync("UserRegistration", true, "User",
                user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnUserCreatedAsync(user);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new AuthResult { Success = true, User = SanitizeUser(user, null) };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            await _auditLogger.LogAsync("UserRegistration", false, "User",
                null, ex.Message, null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Registration failed: " + ex.Message };
        }
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var validationErrors = InputValidator.Validate(request);
        if (validationErrors != null)
        {
            var msg = string.Join(", ", validationErrors.Values.SelectMany(v => v));
            return new AuthResult { Success = false, ErrorMessage = msg };
        }

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null)
        {
            await _auditLogger.LogAsync("Login", false, "User",
                null, "User not found", null, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "User not found");
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        // Solo Mode Gatekeeper
        if (_options.Preset == AuthPreset.Solo && !IsSuperAdmin(user))
        {
            await _auditLogger.LogAsync("Login", false, "User",
                user.Id.ToString(), "Login rejected: System is in Solo mode.", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        if (user.IsDeleted)
        {
            await _auditLogger.LogAsync("Login", false, "User",
                user.Id.ToString(), "Account deleted", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };
        }

        if (!user.IsActive)
        {
            await _auditLogger.LogAsync("Login", false, "User",
                user.Id.ToString(), "Account inactive", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };
        }

        if (_lockoutPolicy.IsLockedOut(user))
        {
            await _auditLogger.LogAsync("Login", false, "User",
                user.Id.ToString(), "Account locked", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked" };
        }

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            var wasLockedBefore = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            _lockoutPolicy.RecordFailedAttempt(user);

            await _userRepository.UpdateAsync(user);
            await _context.SaveChangesAsync();

            if (!wasLockedBefore && _lockoutPolicy.IsLockedOut(user))
                await _eventHandler.OnAccountLockedAsync(user);

            await _auditLogger.LogAsync("Login", false, "User",
                user.Id.ToString(), "Invalid password", user.Id, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "Invalid password");

            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        _lockoutPolicy.ResetAttempts(user);

        if (user.TwoFactorEnabled)
        {
            return new AuthResult
            {
                Success = true,
                RequiresTwoFactor = true,
                User = SanitizeUser(user, null)
            };
        }

        return await ProcessLoginAsync(user, metadata, "Login");
    }

    public async Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata)
    {
        // Find existing user by provider and id, OR by email
        var user = await _userRepository.GetBySocialProviderAsync(provider, providerUserId);

        if (user == null)
        {
            user = await _userRepository.GetByIdentifierAsync(email);
            if (user != null)
            {
                // Solo Mode Gatekeeper (Link Check)
                if (_options.Preset == AuthPreset.Solo && !IsSuperAdmin(user))
                {
                    return new AuthResult { Success = false, ErrorMessage = "Unauthorized login attempt." };
                }

                // Link account
                user.SocialProvider = provider;
                user.SocialProviderId = providerUserId;
                await _userRepository.UpdateAsync(user);
                await _context.SaveChangesAsync();
            }
        }

        if (user == null)
        {
            // Solo Mode: No registration
            if (_options.Preset == AuthPreset.Solo)
            {
                return new AuthResult { Success = false, ErrorMessage = "Unauthorized login attempt." };
            }

            // Restricted Mode: Only existing users
            if (_options.Preset == AuthPreset.Restricted)
            {
                return new AuthResult { Success = false, ErrorMessage = "No existing account found for this email." };
            }

            // Register new user (Public Mode)
            user = new TUser
            {
                Email = email,
                NormalizedEmail = email.Trim().ToUpperInvariant(),
                FullName = fullName,
                SocialProvider = provider,
                SocialProviderId = providerUserId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                EmailConfirmed = true,
                PasswordHash = "!SOCIAL_LOGIN_NO_PASSWORD" // Sentinel for social accounts
            };
            await _userRepository.CreateAsync(user);
            await _eventHandler.OnUserCreatedAsync(user);
            await _context.SaveChangesAsync();
        }

        if (!user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };

        if (user.IsDeleted)
            return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };

        if (user.TwoFactorEnabled)
        {
            return new AuthResult
            {
                Success = true,
                RequiresTwoFactor = true,
                User = SanitizeUser(user, null)
            };
        }

        return await ProcessLoginAsync(user, metadata, "SocialLogin");
    }

    private bool IsSuperAdmin(BaseAuthUser user)
    {
        if (string.Equals(user.UserName, _options.SuperAdmin.Username, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(user.Email, _options.SuperAdmin.Email, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private async Task<AuthResult> ProcessLoginAsync(TUser user, RequestMetadata metadata, string actionType)
    {
        user.LastLoginAt = DateTime.UtcNow;

        List<string> roles;
        List<string> permissions;

        if (_options.Role.EnablePermissionCaching)
        {
            var cacheKey = $"auth_cache_{user.Id}";
            if (!_cache.TryGetValue(cacheKey, out object? cachedObj) || cachedObj is not (List<string> cachedRoles, List<string> cachedPermissions))
            {
                roles = (await _roleRepository.GetRoleNamesByUserIdAsync(user.Id)).ToList();
                permissions = (await _permissionResolver.GetPermissionsAsync(user.Id)).ToList();
                _cache.Set(cacheKey, (roles, permissions), TimeSpan.FromMinutes(10));
            }
            else
            {
                roles = cachedRoles;
                permissions = cachedPermissions;
            }
        }
        else
        {
            roles = (await _roleRepository.GetRoleNamesByUserIdAsync(user.Id)).ToList();
            permissions = (await _permissionResolver.GetPermissionsAsync(user.Id)).ToList();
        }

        if (!_options.Role.AllowMultipleRoles && roles.Count > 1)
            roles = roles.Take(1).ToList();

        var extraClaims = await _claimsEnricher.EnrichAsync(user);

        var tokenFamily = Guid.NewGuid().ToString();
        var refreshTokenValue = _tokenGenerator.GenerateRefreshToken();
        var refreshTokenHash = _tokenGenerator.HashRefreshToken(refreshTokenValue);

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            TokenFamily = tokenFamily,
            ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshToken.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _tokenRepository.CreateAsync(refreshToken);
            await _userRepository.UpdateAsync(user);
            await _auditLogger.LogAsync(actionType, true, "User",
                user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnLoginSuccessAsync(user);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, roles, permissions, extraClaims);

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshTokenValue,
                User = SanitizeUser(user, roles),
                Roles = roles,
                Permissions = permissions
            };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = actionType + " failed: " + ex.Message };
        }
    }

    public async Task<AuthResult> RefreshTokenAsync(string refreshTokenValue, RequestMetadata metadata)
    {
        var hash = _tokenGenerator.HashRefreshToken(refreshTokenValue);
        var token = await _tokenRepository.GetByHashAsync(hash);

        if (token == null || token.IsRevoked || token.ExpiresAt <= DateTime.UtcNow)
        {
            if (token != null && (token.IsRevoked || token.ExpiresAt <= DateTime.UtcNow))
            {
                await _tokenRepository.RevokeFamilyAsync(token.TokenFamily!);
                await _context.SaveChangesAsync();
            }

            await _auditLogger.LogAsync("TokenRefresh", false, "RefreshToken",
                null, "Invalid or expired token", null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Invalid refresh token" };
        }

        var user = await _userRepository.GetByIdAsync(token.UserId);
        if (user == null || user.IsDeleted || !user.IsActive)
        {
            await _auditLogger.LogAsync("TokenRefresh", false, "User",
                token.UserId.ToString(), "User not found or inactive", token.UserId, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "User not found or inactive" };
        }

        // Solo Mode Gatekeeper (Refresh Check)
        if (_options.Preset == AuthPreset.Solo && !IsSuperAdmin(user))
        {
            return new AuthResult { Success = false, ErrorMessage = "Invalid session." };
        }

        // Rotate token
        token.IsRevoked = true;
        token.RevokedAt = DateTime.UtcNow;
        token.ReplacedByToken = "ROTATED";

        var newRefreshTokenValue = _tokenGenerator.GenerateRefreshToken();
        var newRefreshTokenHash = _tokenGenerator.HashRefreshToken(newRefreshTokenValue);

        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            TokenFamily = token.TokenFamily,
            ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshToken.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        };

        var roles = (await _roleRepository.GetRoleNamesByUserIdAsync(user.Id)).ToList();
        if (!_options.Role.AllowMultipleRoles && roles.Count > 1)
            roles = roles.Take(1).ToList();

        var permissions = (await _permissionResolver.GetPermissionsAsync(user.Id)).ToList();
        var extraClaims = await _claimsEnricher.EnrichAsync(user);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _tokenRepository.UpdateAsync(token);
            await _tokenRepository.CreateAsync(newRefreshToken);
            await _auditLogger.LogAsync("TokenRefresh", true, "User",
                user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, roles, permissions, extraClaims);

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = newRefreshTokenValue,
                User = SanitizeUser(user, roles),
                Roles = roles,
                Permissions = permissions
            };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = "Refresh failed: " + ex.Message };
        }
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (!_passwordHasher.VerifyPassword(currentPassword, user.PasswordHash))
        {
            await _auditLogger.LogAsync("PasswordChange", false, "User",
                userId.ToString(), "Wrong current password", userId, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Current password is incorrect" };
        }

        // Validate new password strength
        var passwordError = PasswordValidator.Validate(newPassword, _options.Password);
        if (passwordError != null)
        {
            await _auditLogger.LogAsync("PasswordChange", false, "User",
                userId.ToString(), passwordError, userId, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = passwordError };
        }

        user.PasswordHash = _passwordHasher.HashPassword(newPassword);
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        await _auditLogger.LogAsync("PasswordChange", true, "User",
            userId.ToString(), null, userId, metadata.IpAddress, metadata.UserAgent);
        await _eventHandler.OnPasswordChangedAsync(user);

        return new AuthResult { Success = true };
    }

    public async Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
    {
        if (!_options.EmergencyAccess.Enabled || string.IsNullOrEmpty(_options.EmergencyAccess.Key))
        {
            await _auditLogger.LogAsync("EmergencyAccessUsed", false, "System",
                null, "Emergency access disabled", null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Emergency access is disabled" };
        }

        if (emergencyKey != _options.EmergencyAccess.Key)
        {
            await _auditLogger.LogAsync("EmergencyAccessUsed", false, "System",
                null, "Invalid emergency key", null, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "Invalid emergency key" };
        }

        // Create a synthetic emergency user for token generation
        var emergencyUser = new TUser
        {
            Id = BaseAuthUser.EmergencyAccessUserId,
            UserName = "__emergency__",
            FullName = "Emergency Access"
        };

        var token = _tokenGenerator.GenerateAccessToken(
            emergencyUser,
            new[] { SuperAdminOptions.RoleName, "Emergency" },
            Enumerable.Empty<string>(),
            null,
            _options.EmergencyAccess.TokenExpiryMinutes);

        await _auditLogger.LogAsync("EmergencyAccessUsed", true, "System",
            null, null, null, metadata.IpAddress, metadata.UserAgent);
        await _eventHandler.OnEmergencyAccessUsedAsync(metadata.IpAddress ?? "unknown");

        return new AuthResult
        {
            Success = true,
            AccessToken = token,
            ErrorMessage = null
        };
    }

    public async Task LogoutAsync(string refreshTokenValue)
    {
        var hash = _tokenGenerator.HashRefreshToken(refreshTokenValue);
        var token = await _tokenRepository.GetByHashAsync(hash);
        if (token != null)
        {
            await _tokenRepository.RevokeFamilyAsync(token.TokenFamily!);
            await _context.SaveChangesAsync();
        }
    }

    private static UserDto SanitizeUser(BaseAuthUser user, IEnumerable<string>? roles)
    {
        return UserDto.FromUser(user, roles);
    }

    public async Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata)
    {
        if (!_options.PasswordReset.Enabled)
            return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var validationErrors = InputValidator.Validate(request);
        if (validationErrors != null)
        {
            var msg = string.Join(", ", validationErrors.Values.SelectMany(v => v));
            return new AuthResult { Success = false, ErrorMessage = msg };
        }

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);

        // AUDIT LOGGING: Always log the attempt to prevent timing attacks
        bool userExists = user != null && !user.IsDeleted && user.IsActive && !string.IsNullOrEmpty(user.Email);

        // Solo mode gatekeeper (Forgot password)
        if (userExists && _options.Preset == AuthPreset.Solo && !IsSuperAdmin(user!))
        {
            userExists = false;
        }

        string? logDetails = userExists ? "Password reset initiated." : "Password reset attempt for unknown or inactive user.";

        await _auditLogger.LogAsync("ForgotPassword", true, "User",
            user?.Id.ToString(), logDetails, user?.Id, metadata.IpAddress, metadata.UserAgent);

        if (userExists)
        {
            // Invalidate any prior unused OTPs
            await _otpRepository.InvalidateAllForUserAsync(user!.Id);

            // Generate 6-digit numeric OTP
            var rawOtp = GenerateOtp(6);
            var otpHash = HashOtp(rawOtp, user.Id.ToString());

            var entry = new PasswordResetOtp
            {
                UserId = user.Id,
                OtpHash = otpHash,
                ExpiresAt = DateTime.UtcNow.AddMinutes(_options.PasswordReset.OtpExpiryMinutes),
                IpAddress = metadata.IpAddress
            };

            await _otpRepository.CreateAsync(entry);
            await _context.SaveChangesAsync();

            // Send the email
            var html = BuildOtpEmail(rawOtp, _options.PasswordReset.OtpExpiryMinutes);
            await _mailSender.SendAsync(user.Email!, "Your password reset code", html);
        }

        // Always return success to prevent user enumeration
        return new AuthResult { Success = true };
    }

    public async Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata)
    {
        if (!_options.PasswordReset.Enabled)
            return new AuthResult { Success = false, ErrorMessage = "Password reset is disabled." };

        var validationErrors = InputValidator.Validate(request);
        if (validationErrors != null)
        {
            var msg = string.Join(", ", validationErrors.Values.SelectMany(v => v));
            return new AuthResult { Success = false, ErrorMessage = msg };
        }

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null || user.IsDeleted)
            return new AuthResult { Success = false, ErrorMessage = "Invalid request" };

        // Solo Mode Gatekeeper
        if (_options.Preset == AuthPreset.Solo && !IsSuperAdmin(user))
        {
            return new AuthResult { Success = false, ErrorMessage = "Invalid request" };
        }

        var entry = await _otpRepository.GetLatestValidByUserIdAsync(user.Id);
        if (entry == null)
        {
            await _auditLogger.LogAsync("ResetPassword", false, "User",
                user.Id.ToString(), "OTP not found or expired", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired" };
        }

        if (entry.OtpHash != HashOtp(request.Otp, user.Id.ToString()))
        {
            await _auditLogger.LogAsync("ResetPassword", false, "User",
                user.Id.ToString(), "Wrong OTP", user.Id, metadata.IpAddress, metadata.UserAgent);
            return new AuthResult { Success = false, ErrorMessage = "OTP is invalid or has expired" };
        }

        // Validate new password strength
        var passwordError = PasswordValidator.Validate(request.NewPassword, _options.Password);
        if (passwordError != null)
            return new AuthResult { Success = false, ErrorMessage = passwordError };

        // Mark OTP as used, update password, revoke all sessions
        entry.IsUsed = true;
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _userRepository.UpdateAsync(user);

            // Revoke all active refresh tokens for this user
            var activeTokens = await _context.Set<RefreshToken>()
                .Where(t => t.UserId == user.Id && !t.IsRevoked)
                .ToListAsync();
            foreach (var t in activeTokens)
            {
                t.IsRevoked = true;
                t.RevokedAt = DateTime.UtcNow;
                t.ReplacedByToken = "PASSWORD_RESET";
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = "Password reset failed: " + ex.Message };
        }

        await _auditLogger.LogAsync("ResetPassword", true, "User",
            user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent);
        await _eventHandler.OnPasswordChangedAsync(user);

        return new AuthResult { Success = true };
    }

    // ---- OTP helpers ----

    internal static string GenerateOtp(int length = 6)
    {
        const string chars = "0123456789";
        var data = new byte[length];
        using (var crypto = RandomNumberGenerator.Create())
        {
            crypto.GetBytes(data);
        }
        var result = new StringBuilder(length);
        foreach (byte b in data)
        {
            result.Append(chars[b % chars.Length]);
        }
        return result.ToString();
    }

    internal static string HashOtp(string otp, string salt)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(salt));
        var bytes = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(otp));
        return Convert.ToHexString(bytes).ToLowerInvariant();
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

    public async Task<TwoFactorSetupResult> SetupTwoFactorAsync(Guid userId, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return new TwoFactorSetupResult { Success = false, ErrorMessage = "User not found" };

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        user.TwoFactorSecret = secretBase32;
        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        var issuer = _options.Jwt.Issuer ?? "Zhmdff.Auth";
        var account = user.Email ?? user.UserName ?? user.Id.ToString();
        var qrCodeUri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}?secret={secretBase32}&issuer={Uri.EscapeDataString(issuer)}";

        await _auditLogger.LogAsync("TwoFactorSetup", true, "User",
            userId.ToString(), "2FA setup initiated", userId, metadata.IpAddress, metadata.UserAgent);

        return new TwoFactorSetupResult
        {
            Success = true,
            SharedKey = secretBase32,
            QrCodeUri = qrCodeUri
        };
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(Guid userId, string code, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
            return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (string.IsNullOrEmpty(user.TwoFactorSecret))
            return new AuthResult { Success = false, ErrorMessage = "Two-factor authentication is not set up for this user" };

        var totp = new Totp(Base32Encoding.ToBytes(user.TwoFactorSecret));
        if (totp.VerifyTotp(code, out long timeStepMatched))
        {
            if (!user.TwoFactorEnabled)
            {
                user.TwoFactorEnabled = true;
                await _userRepository.UpdateAsync(user);
                await _context.SaveChangesAsync();
            }

            await _auditLogger.LogAsync("TwoFactorVerify", true, "User",
                userId.ToString(), "2FA verification successful", userId, metadata.IpAddress, metadata.UserAgent);

            return await ProcessLoginAsync(user, metadata, "TwoFactorLogin");
        }

        await _auditLogger.LogAsync("TwoFactorVerify", false, "User",
            userId.ToString(), "Invalid 2FA code", userId, metadata.IpAddress, metadata.UserAgent);

        return new AuthResult { Success = false, ErrorMessage = "Invalid 2FA code" };
    }

    public async Task<AuthResult> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (request.FullName != null) user.FullName = request.FullName;
        if (request.ProfilePhotoUrl != null) user.ProfilePhotoUrl = request.ProfilePhotoUrl;
        if (request.PhoneNumber != null)
        {
            user.PhoneNumber = request.PhoneNumber;
            user.NormalizedPhoneNumber = IdentifierHelper.NormalizePhone(request.PhoneNumber);
        }

        await _userRepository.UpdateAsync(user);
        await _context.SaveChangesAsync();

        await _auditLogger.LogAsync("UpdateProfile", true, "User", userId.ToString(), null, userId, metadata.IpAddress, metadata.UserAgent);

        return new AuthResult { Success = true, User = SanitizeUser(user, null) };
    }
}
