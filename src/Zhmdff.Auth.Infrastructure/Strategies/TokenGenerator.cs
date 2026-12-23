using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Zhmdff.Auth;

public class TokenGenerator : ITokenGenerator
{
    private readonly AuthPackageOptions _options;
    private readonly JwtOptions _jwtOptions;
    private readonly RoleOptions _roleOptions;
    private readonly IClaimsTransformer _transformer;

    public TokenGenerator(
        JwtOptions jwtOptions,
        RoleOptions roleOptions,
        IOptions<AuthPackageOptions> options,
        IClaimsTransformer transformer)
    {
        _jwtOptions = jwtOptions;
        _roleOptions = roleOptions;
        _options = options.Value;
        _transformer = transformer;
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
            new("email_confirmed", user.EmailConfirmed ? "true" : "false"),
            new(ClaimTypes.Name, user.UserName ?? user.FullName ?? ""),
        };

        if (!string.IsNullOrEmpty(_options.ProjectId))
            claims.Add(new("project_id", _options.ProjectId));

        var rolesToInclude = _roleOptions.AllowMultipleRoles ? roles : roles.Take(1);
        foreach (var role in rolesToInclude)
            claims.Add(new(ClaimTypes.Role, role));

        foreach (var perm in permissions)
            claims.Add(new("permission", perm));

        if (additionalClaims != null)
            claims.AddRange(additionalClaims);

        // Allow consumer to add, remove, or replace claims before signing
        var finalClaims = _transformer.Transform(user, claims).ToList();

        var expiryMinutes = overrideExpiryMinutes ?? _jwtOptions.ExpiryMinutes;
        var secret = _jwtOptions.SecretKey;

        if (string.IsNullOrEmpty(secret) || secret.Length < 32)
        {
            throw new InvalidOperationException(
                "Security Risk: AUTH_JWT_SECRET must be at least 32 characters long to protect against brute-force attacks.");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: finalClaims,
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