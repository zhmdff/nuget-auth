using AuthPackage.Entities;
using AuthPackage.Interfaces;
using AuthPackage.Options;
using Microsoft.Extensions.Options;

namespace AuthPackage.Services
{
    public class AuthService<TUser> : IAuthService<TUser> where TUser : BaseUser, new()
    {
        private readonly IUserRepository<TUser> _userRepository;
        private readonly ITokenService _tokenService;
        private readonly IRefreshTokenRepository<TUser> _tokenRepository;
        private readonly IAuditLogRepository _auditRepository;
        private readonly AuthPackageOptions _options;

        public AuthService(
            IUserRepository<TUser> userRepository,
            ITokenService tokenService,
            IRefreshTokenRepository<TUser> tokenRepository,
            IAuditLogRepository auditRepository,
            IOptions<AuthPackageOptions> options)
        {
            _userRepository = userRepository;
            _tokenService = tokenService;
            _tokenRepository = tokenRepository;
            _auditRepository = auditRepository;
            _options = options.Value;
        }

        public async Task<AuthResult> RegisterAsync(
            string identifier,
            string password,
            string? fullName = null,
            string? ipAddress = null,
            string? userAgent = null,
            string? country = null,
            Dictionary<string, object>? additionalData = null)
        {
            // Check if user already exists
            var existingUser = await _userRepository.GetByIdentifierAsync(identifier);
            if (existingUser != null)
            {
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "User already exists with this identifier."
                };
            }

            // Hash password
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);

            // Create user
            var user = new TUser
            {
                PasswordHash = passwordHash,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            // Set identifier (email, username, or phone)
            if (identifier.Contains("@"))
                user.Email = identifier;
            else if (identifier.All(char.IsDigit) || identifier.StartsWith("+"))
                user.PhoneNumber = identifier;
            else
                user.Username = identifier;

            // Set full name if provided (for User type)
            if (user is User userEntity && !string.IsNullOrEmpty(fullName))
            {
                userEntity.FullName = fullName;
            }
            else if (user is Admin adminEntity && !string.IsNullOrEmpty(fullName))
            {
                adminEntity.FullName = fullName;
            }

            var createdUser = await _userRepository.CreateAsync(user);

            // Generate tokens
            var accessToken = _tokenService.GenerateAccessToken(
                createdUser.Id,
                identifier,
                fullName,
                user is Admin ? "Admin" : "User"
            );
            var refreshToken = _tokenService.GenerateRefreshToken();

            // Save refresh token
            await _tokenRepository.SaveRefreshTokenAsync(
                createdUser.Id,
                refreshToken,
                DateTime.UtcNow.AddDays(_options.JwtSettings.RefreshTokenExpirationDays),
                ipAddress: ipAddress,
                userAgent: userAgent
            );

            // Log event
            if (_options.SecuritySettings.EnableAuditLogging)
            {
                await _auditRepository.LogEventAsync(new AuditLog
                {
                    UserId = createdUser.Id,
                    EventType = "Register",
                    TimestampUtc = DateTime.UtcNow,
                    Success = true,
                    IpAddress = ipAddress,
                    UserAgent = userAgent,
                    Country = country
                });
            }

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };
        }

        public async Task<AuthResult> LoginAsync(
            string identifier,
            string password,
            string? ipAddress = null,
            string? userAgent = null,
            string? country = null)
        {
            var user = await _userRepository.GetByIdentifierAsync(identifier);

            // Check if account is locked
            if (user != null && user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
            {
                if (_options.SecuritySettings.EnableAuditLogging)
                {
                    await _auditRepository.LogEventAsync(new AuditLog
                    {
                        UserId = user.Id,
                        EventType = "Login",
                        TimestampUtc = DateTime.UtcNow,
                        Success = false,
                        FailureReason = "Account locked",
                        IpAddress = ipAddress,
                        UserAgent = userAgent,
                        Country = country
                    });
                }

                var remainingTime = (user.LockoutEnd.Value - DateTime.UtcNow).Minutes;
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = $"Account locked. Try again in {remainingTime} minutes."
                };
            }

            // Validate credentials
            var validUser = await _userRepository.ValidateCredentialsAsync(identifier, password);

            if (validUser == null)
            {
                // Handle failed login attempt
                if (user != null)
                {
                    user.FailedLoginAttempts++;

                    if (user.FailedLoginAttempts >= _options.SecuritySettings.MaxFailedLoginAttempts)
                    {
                        user.LockoutEnd = DateTime.UtcNow.AddMinutes(_options.SecuritySettings.LockoutDurationMinutes);
                        user.FailedLoginAttempts = 0;
                    }

                    await _userRepository.UpdateAsync(user);
                }

                if (_options.SecuritySettings.EnableAuditLogging)
                {
                    await _auditRepository.LogEventAsync(new AuditLog
                    {
                        UserId = user?.Id,
                        EventType = "Login",
                        TimestampUtc = DateTime.UtcNow,
                        Success = false,
                        FailureReason = "Invalid credentials",
                        IpAddress = ipAddress,
                        UserAgent = userAgent,
                        Country = country
                    });
                }

                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "Invalid credentials."
                };
            }

            // Check if user is banned (for User type)
            if (validUser is User userEntity && userEntity.IsBanned)
            {
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "Account is banned."
                };
            }

            // Reset failed attempts
            validUser.FailedLoginAttempts = 0;
            validUser.LockoutEnd = null;
            validUser.LastLoginAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(validUser);

            // Get identifier for token
            var userIdentifier = validUser.Email ?? validUser.Username ?? validUser.PhoneNumber ?? "";
            var fullName = validUser is User u ? u.FullName : (validUser is Admin a ? a.FullName : null);

            // Generate tokens
            var accessToken = _tokenService.GenerateAccessToken(
                validUser.Id,
                userIdentifier,
                fullName,
                validUser is Admin ? "Admin" : "User"
            );
            var refreshToken = _tokenService.GenerateRefreshToken();

            // Save refresh token
            await _tokenRepository.SaveRefreshTokenAsync(
                validUser.Id,
                refreshToken,
                DateTime.UtcNow.AddDays(_options.JwtSettings.RefreshTokenExpirationDays),
                ipAddress: ipAddress,
                userAgent: userAgent
            );

            // Log event
            if (_options.SecuritySettings.EnableAuditLogging)
            {
                await _auditRepository.LogEventAsync(new AuditLog
                {
                    UserId = validUser.Id,
                    EventType = "Login",
                    TimestampUtc = DateTime.UtcNow,
                    Success = true,
                    IpAddress = ipAddress,
                    UserAgent = userAgent,
                    Country = country
                });
            }

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };
        }

        public async Task<AuthResult> RefreshTokenAsync(
            string refreshToken,
            string? ipAddress = null,
            string? userAgent = null,
            string? country = null)
        {
            var storedToken = await _tokenRepository.ValidateRefreshTokenAsync(refreshToken);
            
            if (storedToken == null)
            {
                // Check for token reuse attack
                if (_options.SecuritySettings.EnableTokenFamilyTracking)
                {
                    var usedToken = await _tokenRepository.GetRefreshTokenAsync(BCrypt.Net.BCrypt.HashPassword(refreshToken));
                    if (usedToken != null && usedToken.ReplacedByToken != null)
                    {
                        // Revoke entire token family
                        await _tokenRepository.RevokeTokenFamilyAsync(usedToken.TokenFamily!);

                        if (_options.SecuritySettings.EnableAuditLogging)
                        {
                            await _auditRepository.LogEventAsync(new AuditLog
                            {
                                UserId = usedToken.UserId,
                                EventType = "TokenReuse",
                                TimestampUtc = DateTime.UtcNow,
                                Success = false,
                                FailureReason = "Token reuse detected",
                                IpAddress = ipAddress,
                                UserAgent = userAgent,
                                Country = country
                            });
                        }
                    }
                }

                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "Invalid or expired refresh token"
                };
            }

            var user = await _userRepository.GetByIdAsync(storedToken.UserId);
            if (user == null)
            {
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "User not found"
                };
            }

            // Get identifier for token
            var userIdentifier = user.Email ?? user.Username ?? user.PhoneNumber ?? "";
            var fullName = user is User u ? u.FullName : (user is Admin a ? a.FullName : null);

            // Generate new tokens
            var newAccessToken = _tokenService.GenerateAccessToken(
                user.Id,
                userIdentifier,
                fullName,
                user is Admin ? "Admin" : "User"
            );
            var newRefreshToken = _tokenService.GenerateRefreshToken();

            // Save new token with same family
            await _tokenRepository.SaveRefreshTokenAsync(
                user.Id,
                newRefreshToken,
                DateTime.UtcNow.AddDays(_options.JwtSettings.RefreshTokenExpirationDays),
                storedToken.TokenFamily,
                refreshToken,
                ipAddress,
                userAgent
            );

            // Revoke old token
            await _tokenRepository.RevokeRefreshTokenAsync(refreshToken);

            // Log event
            if (_options.SecuritySettings.EnableAuditLogging)
            {
                await _auditRepository.LogEventAsync(new AuditLog
                {
                    UserId = user.Id,
                    EventType = "TokenRefresh",
                    TimestampUtc = DateTime.UtcNow,
                    Success = true,
                    IpAddress = ipAddress,
                    UserAgent = userAgent,
                    Country = country
                });
            }

            return new AuthResult
            {
                Success = true,
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken
            };
        }

        public async Task LogoutAsync(string refreshToken)
        {
            await _tokenRepository.RevokeRefreshTokenAsync(refreshToken);
        }

        public Task<bool> ForgotPasswordAsync(string identifier)
        {
            // TODO: Implement password reset token generation and email sending
            throw new NotImplementedException("Implement password reset logic in your application");
        }

        public Task<bool> ResetPasswordAsync(string token, string newPassword)
        {
            // TODO: Implement password reset logic
            throw new NotImplementedException("Implement password reset logic in your application");
        }

        public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
                return false;

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
                return false;

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _userRepository.UpdateAsync(user);

            return true;
        }

        public Task<bool> VerifyEmailAsync(string token)
        {
            // TODO: Implement email verification logic
            throw new NotImplementedException("Implement email verification logic in your application");
        }
    }
}
