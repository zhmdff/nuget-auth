using AuthPackage.Core.Entities;
using System.Security.Claims;

namespace AuthPackage.Core.Interfaces;

public interface ITokenGenerator
{
    string GenerateAccessToken(BaseAuthUser user, IEnumerable<Claim> additionalClaims);
    string GenerateRefreshToken();
    string HashRefreshToken(string token);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}

public interface ILockoutPolicy
{
    bool IsLockedOut(BaseAuthUser user);
    void RecordFailedAttempt(BaseAuthUser user);
    void ResetAttempts(BaseAuthUser user);
}

public interface IAuditLogger
{
    Task LogAsync(string action, string? entityName = null, string? entityId = null, string? oldValue = null, string? newValue = null, int? userId = null, string? ipAddress = null, string? userAgent = null);
}

public interface IAuthEventHandler
{
    Task OnLoginSuccessAsync(BaseAuthUser user);
    Task OnLoginFailureAsync(string identifier, string reason);
    Task OnUserCreatedAsync(BaseAuthUser user);
}
