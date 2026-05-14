using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class AccountService<TUser> : BaseAuthService<TUser>, IAccountService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly ITokenService<TUser> _tokenService;
    private readonly ILockoutPolicy _lockoutPolicy;
    private readonly IRegistrationPolicy<TUser> _registrationPolicy;
    private readonly IAuditLogger _auditLogger;

    public AccountService(
        AuthServiceDependencies<TUser> deps,
        ITokenService<TUser> tokenService,
        IRegistrationPolicy<TUser> registrationPolicy,
        ILogger<AccountService<TUser>> logger) : base(deps, logger)
    {
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        _registrationPolicy = registrationPolicy ?? throw new ArgumentNullException(nameof(registrationPolicy));
        _lockoutPolicy = deps.LockoutPolicy;
        _auditLogger = deps.AuditLogger;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        var validation = ValidateRequest<RegisterRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var policyResult = await _registrationPolicy.ValidateRegistrationAsync(request, caller);
        if (!policyResult.Success) return new AuthResult { Success = false, ErrorMessage = policyResult.ErrorMessage };

        var passwordResult = ValidatePasswordStrength(request.Password);
        if (!passwordResult.Success) return passwordResult;

        var existing = await _userRepository.GetByIdentifierAsync(request.Email ?? request.UserName ?? request.PhoneNumber ?? request.Identifier ?? "");
        if (existing != null) return new AuthResult { Success = false, ErrorMessage = "User already exists" };

        var email = request.Email;
        var userName = request.UserName;
        var phoneNumber = request.PhoneNumber;

        if (string.IsNullOrEmpty(email) && string.IsNullOrEmpty(userName) && string.IsNullOrEmpty(phoneNumber))
        {
            var ident = request.Identifier;
            if (ident != null && ident.Contains('@')) email = ident;
            else if (ident != null && IdentifierHelper.IsPhoneNumber(ident)) phoneNumber = ident;
            else userName = ident;
        }

        var user = new TUser
        {
            Email = email,
            NormalizedEmail = email?.Trim().ToUpperInvariant(),
            UserName = userName,
            NormalizedUserName = userName?.Trim().ToUpperInvariant(),
            PhoneNumber = phoneNumber,
            NormalizedPhoneNumber = phoneNumber != null ? IdentifierHelper.NormalizePhone(phoneNumber) : null,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            FullName = request.FullName,
            ProfilePhotoUrl = request.ProfilePhotoUrl,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.CreateAsync(user);
            
            // Record initial password to history
            await AddToPasswordHistoryAsync(user.Id, user.PasswordHash);

            await _unitOfWork.SaveChangesAsync();
            await _eventHandler.OnUserCreatedAsync(user);
            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
        }, ex => "Registration failed: " + ex.Message);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var validation = ValidateRequest<LoginRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null)
        {
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "User not found");
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        if (user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked" };

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            var wasLockedBefore = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            _lockoutPolicy.RecordFailedAttempt(user);
            await _userRepository.UpdateAsync(user);
            await _unitOfWork.SaveChangesAsync();

            if (!wasLockedBefore && _lockoutPolicy.IsLockedOut(user))
            {
                await _eventHandler.OnAccountLockedAsync(user);
                await _auditLogger.LogAsync(
                    "AccountLocked", 
                    true, 
                    "User", 
                    user.Id.ToString(), 
                    "Consecutive failed login attempts", 
                    user.Id, 
                    metadata.IpAddress, 
                    metadata.UserAgent,
                    request.Identifier);
            }
            
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "Invalid password");
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        _lockoutPolicy.ResetAttempts(user);
        if (user.TwoFactorEnabled) return new AuthResult { Success = true, RequiresTwoFactor = true, User = UserDto.FromUser(user, null) };

        return await _tokenService.ProcessLoginAsync(user, metadata, "Login");
    }

    public async Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata)
    {
        var user = await _userRepository.GetBySocialProviderAsync(provider, providerUserId);

        if (user == null)
        {
            user = await LinkSocialToExistingUserAsync(provider, providerUserId, email, metadata);
        }

        if (user == null)
        {
            var registrationResult = await ProvisionSocialUserAsync(provider, providerUserId, email, fullName, metadata);
            if (!registrationResult.Success) return new AuthResult { Success = false, ErrorMessage = registrationResult.ErrorMessage };

            user = await _userRepository.GetBySocialProviderAsync(provider, providerUserId);
        }

        if (user == null) return new AuthResult { Success = false, ErrorMessage = "Account login/creation failed" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };
        if (user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };

        if (user.TwoFactorEnabled) return new AuthResult { Success = true, RequiresTwoFactor = true, User = UserDto.FromUser(user, null) };

        return await _tokenService.ProcessLoginAsync(user, metadata, "SocialLogin");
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
        await _unitOfWork.SaveChangesAsync();
        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (!string.IsNullOrEmpty(user.SocialProvider))
        {
            return new AuthResult { Success = false, ErrorMessage = $"This account is linked with {user.SocialProvider}. Please manage your credentials through {user.SocialProvider}." };
        }

        if (!_passwordHasher.VerifyPassword(currentPassword, user.PasswordHash)) return new AuthResult { Success = false, ErrorMessage = "Current password is incorrect" };

        if (currentPassword == newPassword) return new AuthResult { Success = false, ErrorMessage = "New password cannot be the same as current password" };

        var passwordResult = ValidatePasswordStrength(newPassword);
        if (!passwordResult.Success) return passwordResult;

        // Check password history
        var historyCheck = await EnforcePasswordHistoryAsync(userId, newPassword);
        if (!historyCheck.Success) return historyCheck;

        user.PasswordHash = _passwordHasher.HashPassword(newPassword);
        await _userRepository.UpdateAsync(user);

        // Record to history
        await AddToPasswordHistoryAsync(userId, user.PasswordHash);

        await _unitOfWork.SaveChangesAsync();
        await _eventHandler.OnPasswordChangedAsync(user);
        return new AuthResult { Success = true };
    }

    private async Task<TUser?> LinkSocialToExistingUserAsync(string provider, string providerUserId, string email, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdentifierAsync(email);
        if (user == null) return null;

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return null;

        user.SocialProvider = provider;
        user.SocialProviderId = providerUserId;
        await _userRepository.UpdateAsync(user);
        await _unitOfWork.SaveChangesAsync();

        await _auditLogger.LogAsync(
            "SocialAccountLinked", 
            true, 
            "User", 
            user.Id.ToString(), 
            null, 
            user.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            email,
            new Dictionary<string, string?> { ["Provider"] = provider });

        return user;
    }

    private async Task<Result> ProvisionSocialUserAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata)
    {
        if (_options.Preset == AuthPreset.Solo) return Result.Failure("Unauthorized login attempt.");
        if (_options.Preset == AuthPreset.Restricted) return Result.Failure("No existing account found for this email.");

        var user = new TUser
        {
            Email = email,
            NormalizedEmail = email.Trim().ToUpperInvariant(),
            FullName = fullName,
            SocialProvider = provider,
            SocialProviderId = providerUserId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            EmailConfirmed = true,
            PasswordHash = "!SOCIAL_LOGIN_NO_PASSWORD"
        };

        await _userRepository.CreateAsync(user);
        await _unitOfWork.SaveChangesAsync();
        await _eventHandler.OnUserCreatedAsync(user);

        await _auditLogger.LogAsync(
            "SocialAccountProvisioned", 
            true, 
            "User", 
            user.Id.ToString(), 
            null, 
            user.Id, 
            metadata.IpAddress, 
            metadata.UserAgent,
            email,
            new Dictionary<string, string?> { ["Provider"] = provider });

        return Result.Succeeded();
    }
}