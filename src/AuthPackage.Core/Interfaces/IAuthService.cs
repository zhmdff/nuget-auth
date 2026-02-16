using AuthPackage.Core.Entities;

namespace AuthPackage.Core.Interfaces;

public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task LogoutAsync(string refreshToken);
}

public record RegisterRequest(string Identifier, string Password, string? FullName = null, string? Role = "User", int AdminLevel = 0);
public record LoginRequest(string Identifier, string Password);
public record RequestMetadata(string? IpAddress, string? UserAgent);

public class AuthResult
{
    public bool Success { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? ErrorMessage { get; set; }
    public BaseAuthUser? User { get; set; }
}
