using System.Security.Claims;

namespace AuthPackage.Interfaces
{
    public interface ITokenService
    {
        string GenerateAccessToken(int userId, string identifier, string? fullName = null, string? role = null, Dictionary<string, string>? additionalClaims = null);
        string GenerateRefreshToken();
        ClaimsPrincipal? ValidateToken(string token);
    }
}
