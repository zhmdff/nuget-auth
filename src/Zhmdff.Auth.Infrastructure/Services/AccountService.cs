using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class AccountService<TUser> : BaseAuthService<TUser>, IAccountService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly AuthServiceDependencies<TUser> _deps;
    private readonly ITokenService<TUser> _tokenService;
    private readonly ILockoutPolicy _lockoutPolicy;
    private readonly IRegistrationPolicy<TUser> _registrationPolicy;
    private readonly IAuditLogger _auditLogger;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IOneTimeTicketStore _tickets;

    public AccountService(
        AuthServiceDependencies<TUser> deps,
        ITokenService<TUser> tokenService,
        IRegistrationPolicy<TUser> registrationPolicy,
        IOneTimeTicketStore tickets,
        ILogger<AccountService<TUser>> logger) : base(deps, logger)
    {
        _deps = deps;
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        _registrationPolicy = registrationPolicy ?? throw new ArgumentNullException(nameof(registrationPolicy));
        _tickets = tickets ?? throw new ArgumentNullException(nameof(tickets));
        _lockoutPolicy = deps.LockoutPolicy;
        _auditLogger = deps.AuditLogger;
        _refreshTokenRepository = deps.RefreshTokenRepository;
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
            await AddToPasswordHistoryAsync(user.Id, user.PasswordHash);
            await _unitOfWork.SaveChangesAsync();
            await _eventHandler.OnUserCreatedAsync(user);

            if (_options.Register.IssueTokenOnRegistration)
                return await _tokenService.IssueTokenForUserAsync(user);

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
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            await _deps.RecordFailedAttemptAsync(user, metadata, request.Identifier, "Consecutive failed login attempts");
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "Invalid password");

            if (_lockoutPolicy.IsLockedOut(user))
                return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };

            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        // With 2FA the counter is cleared by MfaService after a correct code; clearing it here would let
        // anyone who has the password guess codes without limit.
        if (user.TwoFactorEnabled) return await RequireTwoFactorAsync(user);

        _lockoutPolicy.ResetAttempts(user);
        var loginResult = await _tokenService.ProcessLoginAsync(user, metadata, "Login");
        if (loginResult.Success && request.RememberDevice && _options.DeviceTrust.Enabled)
        {
            var deviceResult = await _tokenService.IssueDeviceTrustTokenAsync(user, metadata);
            if (deviceResult.Success) loginResult.DeviceToken = deviceResult.DeviceToken;
        }
        return loginResult;
    }

    private async Task<AuthResult> RequireTwoFactorAsync(TUser user) => new()
    {
        Success = true,
        RequiresTwoFactor = true,
        MfaToken = await _tickets.CreateAsync(MfaTicket.Purpose, new MfaTicket(user.Id, DateTime.UtcNow + MfaTicket.Life), MfaTicket.Life),
        User = UserDto.FromUser(user, null)
    };

    public async Task<AuthResult> SocialLoginAsync(SocialUserInfo social, RequestMetadata metadata, ClaimsPrincipal? caller = null)
    {
        // If already logged in, link instead of login
        if (caller?.Identity?.IsAuthenticated == true)
        {
            var userIdStr = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdStr, out var callerId))
            {
                return await LinkSocialAccountAsync(callerId, social, metadata);
            }
        }

        var user = await _userRepository.GetBySocialProviderAsync(social.Provider, social.ProviderUserId);

        if (user == null)
        {
            // Industry standard: If user with this email exists but social isn't linked, require confirmation
            if (!string.IsNullOrEmpty(social.Email))
            {
                var existingUser = await _userRepository.GetByIdentifierAsync(social.Email);
                if (existingUser != null)
                {
                    var linkToken = await _tickets.CreateAsync(SocialLinkTicket.Purpose, new SocialLinkTicket(existingUser.Id, social), SocialLinkTicket.Life);
                    return new AuthResult { Success = false, LinkRequired = true, LinkToken = linkToken, Email = social.Email };
                }
            }

            var registrationResult = await ProvisionSocialUserAsync(social.Provider, social.ProviderUserId, social.Email ?? "", social.FullName, metadata);
            if (!registrationResult.Success) return new AuthResult { Success = false, ErrorMessage = registrationResult.ErrorMessage };

            user = await _userRepository.GetBySocialProviderAsync(social.Provider, social.ProviderUserId);
        }

        if (user == null) return new AuthResult { Success = false, ErrorMessage = "Account login/creation failed" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive" };
        if (user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };

        if (user.TwoFactorEnabled) return await RequireTwoFactorAsync(user);

        return await _tokenService.ProcessLoginAsync(user, metadata, "SocialLogin");
    }

    public async Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (user.SocialAccounts.Any(sa => sa.Provider == social.Provider && sa.ProviderUserId == social.ProviderUserId))
            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };

        // Check if this social account is already linked to ANOTHER user
        var existingOther = await _userRepository.GetBySocialProviderAsync(social.Provider, social.ProviderUserId);
        if (existingOther != null)
            return new AuthResult { Success = false, ErrorMessage = "This social account is already linked to another user." };

        user.SocialAccounts.Add(NewSocialAccount(social));

        await _auditLogger.LogAsync("SocialAccountLinked", true, "User", user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent, user.Email, new Dictionary<string, string?> { ["Provider"] = social.Provider }, false);
        await _unitOfWork.SaveChangesAsync();

        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    private static UserSocialAccount NewSocialAccount(SocialUserInfo social) => new()
    {
        Provider = social.Provider,
        ProviderUserId = social.ProviderUserId,
        Email = social.Email,
        LinkedAt = DateTime.UtcNow
    };

    public async Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata)
    {
        const string failed = "Link confirmation failed.";

        var validation = ValidateRequest<ConfirmLinkRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var ticket = await _tickets.ReadAsync<SocialLinkTicket>(SocialLinkTicket.Purpose, request.LinkToken);
        if (ticket == null) return new AuthResult { Success = false, ErrorMessage = "The link request expired. Sign in with the provider again." };
        var social = ticket.Social;

        var user = await _userRepository.GetByIdAsync(ticket.UserId);
        if (user == null || user.IsDeleted || !user.IsActive) return new AuthResult { Success = false, ErrorMessage = failed };
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };

        // Security check: verify password before linking to prevent takeover
        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            await _deps.RecordFailedAttemptAsync(user, metadata, user.Email, "Consecutive failed link confirmations");
            return new AuthResult { Success = false, ErrorMessage = failed, User = UserDto.FromUser(user, null) };
        }

        await _tickets.RemoveAsync(SocialLinkTicket.Purpose, request.LinkToken);

        // Check if this social account is already linked to ANOTHER user
        var existingOther = await _userRepository.GetBySocialProviderAsync(social.Provider, social.ProviderUserId);
        if (existingOther != null)
            return new AuthResult { Success = false, ErrorMessage = "This social account is already linked to another user." };

        user.SocialAccounts.Add(NewSocialAccount(social));

        // Audit log staged before save (AuditLogger internally calls SaveChangesAsync which will save both)
        await _auditLogger.LogAsync("SocialAccountLinkedAfterConfirmation", true, "User", user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent, user.Email, new Dictionary<string, string?> { ["Provider"] = social.Provider }, false);

        // Final save just in case AuditLogger didn't save or failed to commit the full state
        await _unitOfWork.SaveChangesAsync();

        if (user.TwoFactorEnabled) return await RequireTwoFactorAsync(user);

        _lockoutPolicy.ResetAttempts(user);
        var loginResult = await _tokenService.ProcessLoginAsync(user, metadata, "SocialLoginConfirmed");
        // Ensure user is attached for the logging decorator
        loginResult.User = UserDto.FromUser(user);
        return loginResult;
    }

    public async Task<AuthResult> UnlinkSocialAccountAsync(Guid userId, string provider, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        var account = user.SocialAccounts.FirstOrDefault(a => a.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase));
        if (account == null) return new AuthResult { Success = false, ErrorMessage = $"No {provider} account linked." };

        // Security check: don't allow unlinking if it's the only login method
        bool hasPassword = !string.IsNullOrEmpty(user.PasswordHash) && user.PasswordHash != "!SOCIAL_LOGIN_NO_PASSWORD";
        if (!hasPassword && user.SocialAccounts.Count <= 1)
        {
            return new AuthResult { Success = false, ErrorMessage = "Cannot unlink the only login method. Set a password first." };
        }

        user.SocialAccounts.Remove(account);
        await _auditLogger.LogAsync("SocialAccountUnlinked", true, "User", user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent, user.Email, new Dictionary<string, string?> { ["Provider"] = provider }, false);
        await _unitOfWork.SaveChangesAsync();

        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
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

        await _unitOfWork.SaveChangesAsync();
        return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        // Users can change password even if linked with social
        if (!_passwordHasher.VerifyPassword(currentPassword, user.PasswordHash) && user.PasswordHash != "!SOCIAL_LOGIN_NO_PASSWORD") 
            return new AuthResult { Success = false, ErrorMessage = "Current password is incorrect" };

        if (currentPassword == newPassword) return new AuthResult { Success = false, ErrorMessage = "New password cannot be the same as current password" };

        var passwordResult = ValidatePasswordStrength(newPassword);
        if (!passwordResult.Success) return passwordResult;

        // Check password history
        var historyCheck = await EnforcePasswordHistoryAsync(userId, newPassword);
        if (!historyCheck.Success) return historyCheck;

        user.PasswordHash = _passwordHasher.HashPassword(newPassword);

        // Record to history
        await AddToPasswordHistoryAsync(userId, user.PasswordHash);

        await _unitOfWork.SaveChangesAsync();
        if (_options.Password.RevokeSessionsOnChange)
            await _refreshTokenRepository.RevokeAllForUserAsync(userId, "PASSWORD_CHANGED");
        await _tokenService.RevokeAllDeviceTrustTokensAsync(userId);
        await _eventHandler.OnPasswordChangedAsync(user);
        return new AuthResult { Success = true };
    }

    private async Task<TUser?> LinkSocialToExistingUserAsync(string provider, string providerUserId, string email, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdentifierAsync(email);
        if (user == null) return null;

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return null;

        if (user.SocialAccounts.Any(sa => sa.Provider == provider && sa.ProviderUserId == providerUserId)) return user;

        user.SocialAccounts.Add(new UserSocialAccount
        {
            Provider = provider,
            ProviderUserId = providerUserId,
            Email = email,
            LinkedAt = DateTime.UtcNow
        });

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
            new Dictionary<string, string?> { ["Provider"] = provider },
            false);

        await _unitOfWork.SaveChangesAsync();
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
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            EmailConfirmed = true,
            PasswordHash = "!SOCIAL_LOGIN_NO_PASSWORD"
        };

        user.SocialAccounts.Add(new UserSocialAccount
        {
            Provider = provider,
            ProviderUserId = providerUserId,
            Email = email,
            LinkedAt = DateTime.UtcNow
        });

        await _userRepository.CreateAsync(user);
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
            new Dictionary<string, string?> { ["Provider"] = provider },
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }
    }