using Microsoft.Extensions.Options;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Zhmdff.Auth;

public class TokenService<TUser> : ITokenService<TUser> where TUser : BaseAuthUser, new()
{
    private readonly IUserRepository<TUser> _userRepository;
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionResolver _permissionResolver;
    private readonly ITokenGenerator _tokenGenerator;
    private readonly IAuthEventHandler _eventHandler;
    private readonly IUserClaimsEnricher _claimsEnricher;
    private readonly IUnitOfWork<TUser> _unitOfWork;
    private readonly RefreshTokenOptions _refreshTokenOptions;
    private readonly EmergencyAccessOptions _emergencyAccessOptions;
    private readonly RoleOptions _roleOptions;
    private readonly AuthPackageOptions _options;
    private readonly IDistributedCache _cache;
    private readonly IDeviceTrustTokenRepository _deviceTrustTokenRepository;
    private readonly DeviceTrustOptions _deviceTrustOptions;

    private sealed record PermissionCacheEntry(List<string> Roles, List<string> Permissions);
    private readonly ILogger<TokenService<TUser>> _logger;

    public TokenService(
        AuthServiceDependencies<TUser> deps,
        IUserClaimsEnricher claimsEnricher,
        IDistributedCache cache,
        ILogger<TokenService<TUser>> logger,
        IDeviceTrustTokenRepository deviceTrustTokenRepository)
    {
        _userRepository = deps.UserRepository;
        _tokenRepository = deps.RefreshTokenRepository;
        _roleRepository = deps.RoleRepository;
        _permissionResolver = deps.PermissionResolver;
        _tokenGenerator = deps.TokenGenerator;
        _eventHandler = deps.EventHandler;
        _unitOfWork = deps.UnitOfWork;
        _options = deps.Options.Value;

        _claimsEnricher = claimsEnricher;
        _refreshTokenOptions = _options.RefreshToken;
        _emergencyAccessOptions = _options.EmergencyAccess;
        _roleOptions = _options.Role;
        _cache = cache;
        _logger = logger;
        _deviceTrustTokenRepository = deviceTrustTokenRepository;
        _deviceTrustOptions = _options.DeviceTrust;
    }

    public async Task<AuthResult> ProcessLoginAsync(TUser user, RequestMetadata metadata, string actionType)
    {
        user.LastLoginAt = DateTime.UtcNow;
        await _userRepository.LoadSocialAccountsAsync(user); // UserDto lists them
        var (roles, permissions) = await GetRolesAndPermissionsAsync(user.Id);
        var extraClaims = await _claimsEnricher.EnrichAsync(user);

        var tokenFamily = Guid.NewGuid().ToString();
        var refreshTokenValue = _tokenGenerator.GenerateRefreshToken();
        var refreshTokenHash = _tokenGenerator.HashRefreshToken(refreshTokenValue);

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            TokenFamily = tokenFamily,
            ExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenOptions.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        };

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await _tokenRepository.CreateAsync(refreshToken);
            // No UpdateAsync needed for tracked user entity (LastLoginAt was set)
            await _eventHandler.OnLoginSuccessAsync(user);
            await _unitOfWork.SaveChangesAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, roles, permissions, extraClaims);
            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = refreshTokenValue,
                User = UserDto.FromUser(user, roles),
                Roles = roles,
                Permissions = permissions
            };
        }, _ => actionType + " failed");
    }

    // Without the user ID, deleting the account could not find these audit entries. The logging decorator hides it from the client.
    private static UserDto? AuditUser(Guid? userId) => userId is { } id ? new UserDto { Id = id } : null;

    public async Task<AuthResult> RefreshTokenAsync(string refreshTokenValue, RequestMetadata metadata)
    {
        var hash = _tokenGenerator.HashRefreshToken(refreshTokenValue);
        // Stages stop explicitly; an early failure return leaves only an unreported span.
        var stage = AuthActivities.Start("auth.token");
        var token = await _tokenRepository.GetByHashAsync(hash);

        // A duplicate/retried refresh call can still carry the token we just rotated
        // out (client queued a request while the server was briefly unreachable, e.g.
        // an agent restart). Within the grace window, follow the chain to the current
        // tip instead of treating it as a stolen-token reuse.
        if (token is { IsRevoked: true } revoked
            && _refreshTokenOptions.ReuseGraceSeconds > 0
            && revoked.RevokedAt is { } revokedAt
            && DateTime.UtcNow - revokedAt <= TimeSpan.FromSeconds(_refreshTokenOptions.ReuseGraceSeconds)
            && !string.IsNullOrEmpty(revoked.ReplacedByTokenHash))
        {
            var child = await _tokenRepository.GetByHashAsync(revoked.ReplacedByTokenHash);
            if (child is not null && !child.IsRevoked && child.ExpiresAt > DateTime.UtcNow)
                token = child;
        }

        stage?.Dispose();

        if (token == null || token.IsRevoked || token.ExpiresAt <= DateTime.UtcNow)
        {
            if (token != null && (token.IsRevoked || token.ExpiresAt <= DateTime.UtcNow))
            {
                await _tokenRepository.RevokeFamilyAsync(token.TokenFamily!);
                await _unitOfWork.SaveChangesAsync();
            }
            return new AuthResult { Success = false, ErrorMessage = "Invalid refresh token", User = AuditUser(token?.UserId) };
        }

        stage = AuthActivities.Start("auth.user");
        // Roles come from GetRolesAndPermissionsAsync below, so skip the UserRoles/Role split-query graph.
        var user = await _userRepository.FindByIdAsync(token.UserId);
        if (user == null || user.IsDeleted || !user.IsActive)
        {
            stage?.Dispose();
            return new AuthResult { Success = false, ErrorMessage = "User not found or inactive", User = AuditUser(token.UserId) };
        }
        stage?.Dispose();

        if (_options.Preset == AuthPreset.Solo && !await _permissionResolver.IsSuperAdminAsync(user)) return new AuthResult { Success = false, ErrorMessage = "Invalid session.", User = AuditUser(token.UserId) };

        await _userRepository.LoadSocialAccountsAsync(user); // UserDto lists them

        var newRefreshTokenValue = _tokenGenerator.GenerateRefreshToken();
        var newRefreshTokenHash = _tokenGenerator.HashRefreshToken(newRefreshTokenValue);

        token.IsRevoked = true;
        token.RevokedAt = DateTime.UtcNow;
        token.ReplacedByToken = "ROTATED";
        token.ReplacedByTokenHash = newRefreshTokenHash;

        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            TokenFamily = token.TokenFamily,
            ExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenOptions.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        };

        stage = AuthActivities.Start("auth.roles");
        var (roles, permissions) = await GetRolesAndPermissionsAsync(user.Id);
        stage?.Dispose();
        stage = AuthActivities.Start("auth.claims");
        var extraClaims = await _claimsEnricher.EnrichAsync(user);
        stage?.Dispose();

        using var rotate = AuthActivities.Start("auth.rotate");
        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            // token is already tracked, no need for UpdateAsync
            await _tokenRepository.CreateAsync(newRefreshToken);
            await _unitOfWork.SaveChangesAsync();

            var accessToken = _tokenGenerator.GenerateAccessToken(user, roles, permissions, extraClaims);
            return new AuthResult
            {
                Success = true,
                AccessToken = accessToken,
                RefreshToken = newRefreshTokenValue,
                User = UserDto.FromUser(user, roles),
                Roles = roles,
                Permissions = permissions
            };
        }, _ => "Refresh failed");
    }

    public async Task<Guid?> LogoutAsync(string refreshTokenValue)
    {
        var hash = _tokenGenerator.HashRefreshToken(refreshTokenValue);
        var token = await _tokenRepository.GetByHashAsync(hash);
        if (token != null)
        {
            var userId = token.UserId;
            await _tokenRepository.RevokeFamilyAsync(token.TokenFamily!);
            await _unitOfWork.SaveChangesAsync();
            return userId;
        }
        return null;
    }

    public async Task<AuthResult> IssueDeviceTrustTokenAsync(TUser user, RequestMetadata metadata)
    {
        var tokenValue = _tokenGenerator.GenerateRefreshToken();
        var tokenHash = _tokenGenerator.HashRefreshToken(tokenValue);

        var deviceToken = new DeviceTrustToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(_deviceTrustOptions.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        };

        await _deviceTrustTokenRepository.CreateAsync(deviceToken);
        await _unitOfWork.SaveChangesAsync();

        return new AuthResult { Success = true, DeviceToken = tokenValue };
    }

    public async Task<AuthResult> RedeemDeviceTrustTokenAsync(string tokenValue, RequestMetadata metadata)
    {
        var hash = _tokenGenerator.HashRefreshToken(tokenValue);
        var token = await _deviceTrustTokenRepository.GetByHashAsync(hash);

        if (token == null || token.IsRevoked || token.ExpiresAt <= DateTime.UtcNow)
            return new AuthResult { Success = false, ErrorMessage = "Invalid device token", User = AuditUser(token?.UserId) };

        var user = await _userRepository.GetByIdAsync(token.UserId);
        if (user == null || user.IsDeleted || !user.IsActive)
            return new AuthResult { Success = false, ErrorMessage = "User not found or inactive", User = AuditUser(token.UserId) };

        await _deviceTrustTokenRepository.RevokeAsync(token.Id);
        // RevokeAsync writes via ExecuteUpdateAsync, which bypasses the change tracker — if `token`
        // is a tracked entity (e.g. a long-lived context reused across calls), a later GetByHashAsync
        // on this same context would return this same stale (still-unrevoked) tracked instance via
        // identity resolution. Mirror the DB write onto the tracked instance so reuse is rejected.
        token.IsRevoked = true;
        token.RevokedAt = DateTime.UtcNow;

        var newTokenValue = _tokenGenerator.GenerateRefreshToken();
        var newTokenHash = _tokenGenerator.HashRefreshToken(newTokenValue);
        await _deviceTrustTokenRepository.CreateAsync(new DeviceTrustToken
        {
            UserId = user.Id,
            TokenHash = newTokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(_deviceTrustOptions.ExpiryDays),
            IpAddress = metadata.IpAddress,
            UserAgent = metadata.UserAgent
        });
        await _unitOfWork.SaveChangesAsync();

        var loginResult = await ProcessLoginAsync(user, metadata, "DeviceLogin");
        if (loginResult.Success) loginResult.DeviceToken = newTokenValue;
        return loginResult;
    }

    public async Task ForgetDeviceTrustTokenAsync(string tokenValue)
    {
        var hash = _tokenGenerator.HashRefreshToken(tokenValue);
        var token = await _deviceTrustTokenRepository.GetByHashAsync(hash);
        if (token != null && !token.IsRevoked)
        {
            await _deviceTrustTokenRepository.RevokeAsync(token.Id);
            // Keep the tracked instance in sync — see comment in RedeemDeviceTrustTokenAsync.
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync();
        }
    }

    public async Task RevokeAllDeviceTrustTokensAsync(Guid userId)
    {
        await _deviceTrustTokenRepository.RevokeAllForUserAsync(userId);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata)
    {
        if (!_emergencyAccessOptions.Enabled || string.IsNullOrEmpty(_emergencyAccessOptions.KeyHash))
        {
            return new AuthResult { Success = false, ErrorMessage = "Emergency access is disabled" };
        }

        byte[] incomingHash;
        try
        {
            incomingHash = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(emergencyKey));
        }
        catch
        {
            return new AuthResult { Success = false, ErrorMessage = "Invalid emergency key" };
        }

        byte[] configHash;
        try
        {
            configHash = Convert.FromBase64String(_emergencyAccessOptions.KeyHash);
        }
        catch
        {
            return new AuthResult { Success = false, ErrorMessage = "Emergency access misconfigured" };
        }

        if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(incomingHash, configHash))
        {
            return new AuthResult { Success = false, ErrorMessage = "Invalid emergency key" };
        }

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
            _emergencyAccessOptions.TokenExpiryMinutes);

        await _eventHandler.OnEmergencyAccessUsedAsync(metadata.IpAddress ?? "unknown");

        return new AuthResult { Success = true, AccessToken = token };
    }

    public async Task<AuthResult> IssueTokenForUserAsync(TUser user, IEnumerable<Claim>? additionalClaims = null, int? expiryMinutes = null)
    {
        var (roles, permissions) = await GetRolesAndPermissionsAsync(user.Id);
        var enrichedClaims = await _claimsEnricher.EnrichAsync(user);
        var allExtra = enrichedClaims.Concat(additionalClaims ?? Enumerable.Empty<Claim>());

        var accessToken = _tokenGenerator.GenerateAccessToken(user, roles, permissions, allExtra, expiryMinutes);
        return new AuthResult
        {
            Success = true,
            AccessToken = accessToken,
            User = UserDto.FromUser(user, roles),
            Roles = roles,
            Permissions = permissions
        };
    }

    private async Task<(List<string> roles, List<string> permissions)> GetRolesAndPermissionsAsync(Guid userId)
    {
        if (_roleOptions.EnablePermissionCaching)
        {
            var cacheKey = $"auth_cache_{userId}";
            var cached = await _cache.GetStringAsync(cacheKey);
            if (cached != null)
            {
                try
                {
                    var entry = JsonSerializer.Deserialize<PermissionCacheEntry>(cached);
                    if (entry != null) return (entry.Roles, entry.Permissions);
                }
                catch
                {
                    // Deserialization failure → treat as cache miss
                }
            }

            var r = (await _roleRepository.GetRoleNamesByUserIdAsync(userId)).ToList();
            var p = (await _permissionResolver.GetPermissionsAsync(userId)).ToList();
            if (!_roleOptions.AllowMultipleRoles && r.Count > 1) r = r.Take(1).ToList();

            var serialized = JsonSerializer.Serialize(new PermissionCacheEntry(r, p));
            await _cache.SetStringAsync(cacheKey, serialized, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_roleOptions.PermissionCacheMinutes)
            });
            return (r, p);
        }

        var roles = (await _roleRepository.GetRoleNamesByUserIdAsync(userId)).ToList();
        var permissions = (await _permissionResolver.GetPermissionsAsync(userId)).ToList();
        if (!_roleOptions.AllowMultipleRoles && roles.Count > 1) roles = roles.Take(1).ToList();
        return (roles, permissions);
    }
}