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

        var created = await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.CreateAsync(user);
            await AddToPasswordHistoryAsync(user.Id, user.PasswordHash);
            await _unitOfWork.SaveChangesAsync();
            await _eventHandler.OnUserCreatedAsync(user);

            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
        }, _ => "Registration failed");

        // An admin who creates a user must stay logged in as themselves.
        var createdByLoggedInCaller = caller?.Identity?.IsAuthenticated == true;
        if (!created.Success || createdByLoggedInCaller || !_options.Register.IssueTokenOnRegistration) return created;

        // After the transaction: ProcessLoginAsync opens its own. The account exists by now, so if only the
        // session fails, still report success; the user can log in.
        var login = await _tokenService.ProcessLoginAsync(user, metadata, "Registration");
        return login.Success ? login : created;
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

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return new AuthResult { Success = false, ErrorMessage = "Invalid credentials", User = UserDto.FromUser(user, null) };
        if (user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive", User = UserDto.FromUser(user, null) };
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd, User = UserDto.FromUser(user, null) };

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            await _deps.RecordFailedAttemptAsync(user, metadata, request.Identifier, "Consecutive failed login attempts");
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "Invalid password");

            if (_lockoutPolicy.IsLockedOut(user))
                return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd, User = UserDto.FromUser(user, null) };

            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials", User = UserDto.FromUser(user, null) };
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
            var existingUser = string.IsNullOrWhiteSpace(social.Email)
                ? null
                : await _userRepository.GetByEmailAsync(social.Email.Trim().ToUpperInvariant());

            if (existingUser == null)
            {
                var registrationResult = await ProvisionSocialUserAsync(social, metadata);
                if (!registrationResult.Success) return new AuthResult { Success = false, ErrorMessage = registrationResult.ErrorMessage };
            }
            else if (social.EmailVerified && existingUser.EmailConfirmed && !existingUser.HasPassword)
            {
                // Both sides proved the same email, and there is no password to ask for.
                var linked = await LinkSocialAccountAsync(existingUser.Id, social, metadata);
                if (!linked.Success) return linked;
            }
            else if (social.EmailVerified && !existingUser.EmailConfirmed && existingUser.IsActive
                     && _options.OAuth.ReplaceUnconfirmedAccounts && !await _permissionResolver.IsSuperAdminAsync(existingUser))
            {
                var replaced = await GiveAccountToEmailOwnerAsync(existingUser, social, metadata);
                if (!replaced.Success) return replaced;
            }
            else
            {
                var linkToken = await _tickets.CreateAsync(SocialLinkTicket.Purpose, new SocialLinkTicket(existingUser.Id, social), SocialLinkTicket.Life);
                return new AuthResult { Success = false, LinkRequired = true, LinkToken = linkToken, Email = social.Email };
            }

            user = await _userRepository.GetBySocialProviderAsync(social.Provider, social.ProviderUserId);
        }

        if (user == null) return new AuthResult { Success = false, ErrorMessage = "Account login/creation failed" };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = "Account is inactive", User = UserDto.FromUser(user, null) };
        if (user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "Account does not exist" };

        await _userRepository.LoadSocialAccountsAsync(user);
        UpdateProviderToken(user, social);
        await _unitOfWork.SaveChangesAsync();

        if (user.TwoFactorEnabled) return await RequireTwoFactorAsync(user);

        return await _tokenService.ProcessLoginAsync(user, metadata, "SocialLogin");
    }

    public async Task<AuthResult> LinkSocialAccountAsync(Guid userId, SocialUserInfo social, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        if (user.SocialAccounts.Any(sa => sa.Provider == social.Provider && sa.ProviderUserId == social.ProviderUserId))
        {
            UpdateProviderToken(user, social);
            await _unitOfWork.SaveChangesAsync();
            return new AuthResult { Success = true, User = UserDto.FromUser(user, null) };
        }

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
        LinkedAt = DateTime.UtcNow,
        ProviderRefreshToken = social.ProtectedRefreshToken,
        ProviderClientId = social.ClientId
    };

    /// <summary>Keeps the newest provider token, which account deletion needs. Does not save.</summary>
    private static void UpdateProviderToken(TUser user, SocialUserInfo social)
    {
        var account = user.SocialAccounts.FirstOrDefault(sa => sa.Provider == social.Provider && sa.ProviderUserId == social.ProviderUserId);
        if (account == null || social.ProtectedRefreshToken == null) return;
        account.ProviderRefreshToken = social.ProtectedRefreshToken;
        account.ProviderClientId = social.ClientId;
    }

    public async Task<AuthResult> ConfirmSocialLinkAsync(ConfirmLinkRequest request, RequestMetadata metadata)
    {
        const string failed = "Link confirmation failed.";

        var validation = ValidateRequest<ConfirmLinkRequest, AuthResult>(request);
        if (!validation.Success) return validation;

        var ticket = await _tickets.ReadAsync<SocialLinkTicket>(SocialLinkTicket.Purpose, request.LinkToken);
        if (ticket == null) return new AuthResult { Success = false, ErrorMessage = "The link request expired. Sign in with the provider again." };
        var social = ticket.Social;

        var user = await _userRepository.GetByIdAsync(ticket.UserId);
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = failed };
        if (!user.IsActive) return new AuthResult { Success = false, ErrorMessage = failed, User = UserDto.FromUser(user, null) };
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd, User = UserDto.FromUser(user, null) };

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
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        var account = user.SocialAccounts.FirstOrDefault(a => a.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase));
        if (account == null) return new AuthResult { Success = false, ErrorMessage = $"No {provider} account linked." };

        // Security check: don't allow unlinking if it's the only login method
        if (!user.HasPassword && user.SocialAccounts.Count <= 1)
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
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "User not found" };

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
        if (user == null || user.IsDeleted) return new AuthResult { Success = false, ErrorMessage = "User not found" };

        // An access token alone must not be enough: whoever stole it could set a password and keep the account.
        if (!user.HasPassword) return new AuthResult { Success = false, ErrorMessage = "This account has no password. Set one with a password reset code." };
        if (_lockoutPolicy.IsLockedOut(user)) return new AuthResult { Success = false, ErrorMessage = "Account is temporarily locked", LockoutEnd = user.LockoutEnd };
        if (!_passwordHasher.VerifyPassword(currentPassword, user.PasswordHash))
        {
            await _deps.RecordFailedAttemptAsync(user, metadata, user.Email ?? user.UserName, "Consecutive failed password changes");
            return new AuthResult { Success = false, ErrorMessage = "Current password is incorrect" };
        }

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

    /// <summary>
    /// Someone registered this email without confirming it, and the provider now proves who owns it.
    /// Everything the first person could still log in with is removed.
    /// </summary>
    private Task<AuthResult> GiveAccountToEmailOwnerAsync(TUser user, SocialUserInfo social, RequestMetadata metadata) =>
        _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.LoadSocialAccountsAsync(user);
            user.SocialAccounts.Clear();
            user.PasswordHash = BaseAuthUser.NoPasswordHash;
            user.TwoFactorEnabled = false;
            user.TwoFactorSecret = null;
            user.PhoneNumber = null;
            user.NormalizedPhoneNumber = null;
            user.PhoneNumberConfirmed = false;
            user.EmailConfirmed = true;
            _lockoutPolicy.ResetAttempts(user);
            user.SocialAccounts.Add(NewSocialAccount(social));

            await _refreshTokenRepository.RevokeAllForUserAsync(user.Id, "EMAIL_OWNER_CHANGED");
            await _tokenService.RevokeAllDeviceTrustTokensAsync(user.Id);
            await _auditLogger.LogAsync("UnconfirmedAccountReplaced", true, "User", user.Id.ToString(), null, user.Id, metadata.IpAddress, metadata.UserAgent, user.Email, new Dictionary<string, string?> { ["Provider"] = social.Provider }, false);
            await _unitOfWork.SaveChangesAsync();
            return new AuthResult { Success = true };
        }, _ => "Account login/creation failed");

    private async Task<Result> ProvisionSocialUserAsync(SocialUserInfo social, RequestMetadata metadata)
    {
        if (_options.Preset == AuthPreset.Solo) return Result.Failure("Unauthorized login attempt.");
        if (_options.Preset == AuthPreset.Restricted) return Result.Failure("No existing account found for this email.");

        // null and not "": the unique index allows many users without an email, but only one with an empty text.
        var email = string.IsNullOrWhiteSpace(social.Email) ? null : social.Email.Trim();
        var user = new TUser
        {
            Email = email,
            NormalizedEmail = email?.ToUpperInvariant(),
            FullName = social.FullName?.Length > 100 ? social.FullName[..100] : social.FullName, // column length
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            EmailConfirmed = email != null && social.EmailVerified,
            PasswordHash = BaseAuthUser.NoPasswordHash
        };

        user.SocialAccounts.Add(NewSocialAccount(social));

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
            new Dictionary<string, string?> { ["Provider"] = social.Provider },
            false);

        await _unitOfWork.SaveChangesAsync();
        return Result.Succeeded();
    }
    }