using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace AuthPackage.Infrastructure.Strategies;

public class TokenGenerator : ITokenGenerator
{
    private readonly AuthPackageOptions _options;

    public TokenGenerator(IOptions<AuthPackageOptions> options)
    {
        _options = options.Value;
    }

    public string GenerateAccessToken(
        BaseAuthUser user,
        IEnumerable<string> roles,
        IEnumerable<string> permissions,
        IEnumerable<Claim>? additionalClaims = null,
        int? overrideExpiryMinutes = null)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? ""),
            new(ClaimTypes.Name, user.UserName ?? user.FullName ?? ""),
        };

        // Project ID claim for multi-project isolation
        if (!string.IsNullOrEmpty(_options.ProjectId))
            claims.Add(new("project_id", _options.ProjectId));

        // Roles as repeated claims (standard JWT pattern)
        var rolesToInclude = _options.Role.AllowMultipleRoles ? roles : roles.Take(1);
        foreach (var role in rolesToInclude)
            claims.Add(new(ClaimTypes.Role, role));

        // Permissions as repeated claims
        foreach (var perm in permissions)
            claims.Add(new("permission", perm));

        if (additionalClaims != null)
            claims.AddRange(additionalClaims);

        var expiryMinutes = overrideExpiryMinutes ?? _options.Jwt.ExpiryMinutes;
        var secret = _options.Jwt.SecretKey;
        
        if (string.IsNullOrEmpty(secret) || secret.Length < 32)
        {
            throw new InvalidOperationException(
                "Security Risk: AUTH_JWT_SECRET must be at least 32 characters long to protect against brute-force attacks.");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Jwt.Issuer,
            audience: _options.Jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomNumber = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        return Convert.ToBase64String(randomNumber);
    }

    public string HashRefreshToken(string token)
    {
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(hashedBytes);
    }
}
