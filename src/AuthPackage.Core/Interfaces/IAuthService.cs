using AuthPackage.Core.DTOs;
using AuthPackage.Core.Entities;
using System.ComponentModel.DataAnnotations;

namespace AuthPackage.Core.Interfaces;

public interface IAuthService<TUser> where TUser : BaseAuthUser, new()
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, RequestMetadata metadata);
    Task<AuthResult> LoginAsync(LoginRequest request, RequestMetadata metadata);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, RequestMetadata metadata);
    Task<AuthResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, RequestMetadata metadata);
    Task LogoutAsync(string refreshToken);
    Task<AuthResult> EmergencyLoginAsync(string emergencyKey, RequestMetadata metadata);
    Task<AuthResult> SocialLoginAsync(string provider, string providerUserId, string email, string? fullName, RequestMetadata metadata);
    Task<AuthResult> ForgotPasswordAsync(ForgotPasswordRequest request, RequestMetadata metadata);
    Task<AuthResult> ResetPasswordAsync(ResetPasswordRequest request, RequestMetadata metadata);
}

public record RegisterRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MinLength(1, ErrorMessage = "Identifier cannot be empty.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier,

    [property: Required(ErrorMessage = "Password is required.")]
    [property: MinLength(1, ErrorMessage = "Password cannot be empty.")]
    [property: MaxLength(128, ErrorMessage = "Password cannot exceed 128 characters.")]
    string Password,

    [property: MaxLength(100, ErrorMessage = "FullName cannot exceed 100 characters.")]
    string? FullName = null,

    [property: MaxLength(256, ErrorMessage = "Email cannot exceed 256 characters.")]
    [property: EmailAddress(ErrorMessage = "Email format is invalid.")]
    string? Email = null,

    [property: MaxLength(20, ErrorMessage = "PhoneNumber cannot exceed 20 characters.")]
    string? PhoneNumber = null,

    [property: MaxLength(256, ErrorMessage = "UserName cannot exceed 256 characters.")]
    string? UserName = null);

public record LoginRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MinLength(1, ErrorMessage = "Identifier cannot be empty.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier,

    [property: Required(ErrorMessage = "Password is required.")]
    [property: MinLength(1, ErrorMessage = "Password cannot be empty.")]
    [property: MaxLength(128, ErrorMessage = "Password cannot exceed 128 characters.")]
    string Password);

public record ForgotPasswordRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier);

public record ResetPasswordRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier,

    [property: Required(ErrorMessage = "OTP is required.")]
    [property: StringLength(6, MinimumLength = 6, ErrorMessage = "OTP must be exactly 6 digits.")]
    string Otp,

    [property: Required(ErrorMessage = "NewPassword is required.")]
    [property: MinLength(1, ErrorMessage = "NewPassword cannot be empty.")]
    [property: MaxLength(128, ErrorMessage = "NewPassword cannot exceed 128 characters.")]
    string NewPassword);
public record RequestMetadata(string? IpAddress, string? UserAgent);

public class AuthResult
{
    public bool Success { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? ErrorMessage { get; set; }
    public UserDto? User { get; set; }
    public IEnumerable<string>? Roles { get; set; }
    public IEnumerable<string>? Permissions { get; set; }
}
