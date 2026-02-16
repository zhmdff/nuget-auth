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

    public string GenerateAccessToken(BaseAuthUser user, IEnumerable<Claim> additionalClaims)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? ""),
            new(ClaimTypes.Name, user.Username ?? user.FullName ?? ""),
            new(ClaimTypes.Role, user.Role),
            new("AdminLevel", user.AdminLevel.ToString())
        };

        claims.AddRange(additionalClaims);

        var expiryMinutes = _options.Jwt.ExpiryMinutes;
        
        // Example role-based logic: Admins get shorter session for security, or longer if requested
        if (user.Role == "Admin" || user.Role == "SuperAdmin")
        {
            // expiryMinutes = 15; // Shorter for admins
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Jwt.SecretKey));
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
