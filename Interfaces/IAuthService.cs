namespace AuthPackage.Interfaces
{
    public interface IAuthService<TUser> where TUser : class
    {
        Task<AuthResult> RegisterAsync(string identifier, string password, string? fullName = null, string? ipAddress = null, string? userAgent = null, string? country = null, Dictionary<string, object>? additionalData = null);
        Task<AuthResult> LoginAsync(string identifier, string password, string? ipAddress = null, string? userAgent = null, string? country = null);
        Task<AuthResult> RefreshTokenAsync(string refreshToken, string? ipAddress = null, string? userAgent = null, string? country = null);
        Task LogoutAsync(string refreshToken);
        Task<bool> ForgotPasswordAsync(string identifier);
        Task<bool> ResetPasswordAsync(string token, string newPassword);
        Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
        Task<bool> VerifyEmailAsync(string token);
    }

    public class AuthResult
    {
        public bool Success { get; set; }
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public string? ErrorMessage { get; set; }
        public Dictionary<string, object>? Data { get; set; }
    }
}
