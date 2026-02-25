using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Data;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace AuthPackage.Infrastructure.Services;

public class AuthService<TUser> : IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IUserRepository<TUser> _userRepository;
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly ITokenGenerator _tokenGenerator;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILockoutPolicy _lockoutPolicy;
    private readonly IAuditLogger _auditLogger;
    private readonly IAuthEventHandler _eventHandler;
    private readonly AuthDbContext<TUser> _context;
    private readonly AuthPackageOptions _options;

    public AuthService(
        IUserRepository<TUser> userRepository,
        IRefreshTokenRepository tokenRepository,
        ITokenGenerator tokenGenerator,
        IPasswordHasher passwordHasher,
        ILockoutPolicy lockoutPolicy,
        IAuditLogger auditLogger,
        IAuthEventHandler eventHandler,
        AuthDbContext<TUser> context,
        IOptions<AuthPackageOptions> options)
    {
        _userRepository = userRepository;
        _tokenRepository = tokenRepository;
        _tokenGenerator = tokenGenerator;
        _passwordHasher = passwordHasher;
        _lockoutPolicy = lockoutPolicy;
        _auditLogger = auditLogger;
        _eventHandler = eventHandler;
        _context = context;
        _options = options.Value;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata)
    {
        var existing = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (existing != null)
        {
            return new AuthResult { Success = false, ErrorMessage = "User already exists" };
        }

        var user = new TUser
        {
            Email = request.Identifier.Contains("@") ? request.Identifier : null,
            Username = !request.Identifier.Contains("@") ? request.Identifier : null,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            FullName = request.FullName,
            Role = request.Role ?? "User",
            AdminLevel = request.AdminLevel,
            CreatedAt = DateTime.UtcNow
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _userRepository.CreateAsync(user);
            await _context.SaveChangesAsync(); // Get the ID

            await _auditLogger.LogAsync("UserRegistration", "User", user.Id.ToString(), null, "Created", user.Id, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnUserCreatedAsync(user);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new AuthResult { Success = true, User = user };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = "Registration failed: " + ex.Message + " | Inner: " + ex.InnerException?.Message };
        }
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata)
    {
        var user = await _userRepository.GetByIdentifierAsync(request.Identifier);
        if (user == null)
        {
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        if (_lockoutPolicy.IsLockedOut(user))
        {
            return new AuthResult { Success = false, ErrorMessage = "Account is locked" };
        }

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            _lockoutPolicy.RecordFailedAttempt(user);
            await _context.SaveChangesAsync();
            await _eventHandler.OnLoginFailureAsync(request.Identifier, "Invalid password");
            return new AuthResult { Success = false, ErrorMessage = "Invalid credentials" };
        }

        _lockoutPolicy.ResetAttempts(user);
        user.LastLoginAt = DateTime.UtcNow;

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
            await _auditLogger.LogAsync("Login", "User", user.Id.ToString(), null, "Success", user.Id, metadata.IpAddress, metadata.UserAgent);
            await _eventHandler.OnLoginSuccessAsync(user);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, Enumerable.Empty<Claim>());

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshTokenValue,
                User = user
            };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = "Login failed: " + ex.Message + " | Inner: " + ex.InnerException?.Message };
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
                // Potential reuse attack or expired, revoke family
                await _tokenRepository.RevokeFamilyAsync(token.TokenFamily!);
                await _context.SaveChangesAsync();
            }
            return new AuthResult { Success = false, ErrorMessage = "Invalid refresh token" };
        }

        var user = await _userRepository.GetByIdAsync(token.UserId);
        if (user == null || !user.IsActive)
        {
            return new AuthResult { Success = false, ErrorMessage = "User not found or inactive" };
        }

        // Token rotation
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

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _tokenRepository.UpdateAsync(token);
            await _tokenRepository.CreateAsync(newRefreshToken);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, Enumerable.Empty<Claim>());

            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = newRefreshTokenValue,
                User = user
            };
        }
        catch (Exception ex)
        {
            try { await transaction.RollbackAsync(); } catch { }
            return new AuthResult { Success = false, ErrorMessage = "Refresh failed: " + ex.Message + " | Inner: " + ex.InnerException?.Message };
        }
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
}
