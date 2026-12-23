using System.ComponentModel.DataAnnotations;

namespace Zhmdff.Auth;

// --- Auth Requests ---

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
    string? UserName = null,

    [property: MaxLength(500, ErrorMessage = "ProfilePhotoUrl cannot exceed 500 characters.")]
    string? ProfilePhotoUrl = null);

public record UpdateProfileRequest(
    [property: MaxLength(100, ErrorMessage = "FullName cannot exceed 100 characters.")]
    string? FullName = null,

    [property: MaxLength(500, ErrorMessage = "ProfilePhotoUrl cannot exceed 500 characters.")]
    string? ProfilePhotoUrl = null,

    [property: MaxLength(20, ErrorMessage = "PhoneNumber cannot exceed 20 characters.")]
    string? PhoneNumber = null);

public record LoginRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MinLength(1, ErrorMessage = "Identifier cannot be empty.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier,

    [property: Required(ErrorMessage = "Password is required.")]
    [property: MinLength(1, ErrorMessage = "Password cannot be empty.")]
    [property: MaxLength(128, ErrorMessage = "Password cannot exceed 128 characters.")]
    string Password,

    bool RememberDevice = false);

public record RefreshRequest(string RefreshToken);

public record DeviceTokenRequest(
    [property: Required(ErrorMessage = "DeviceToken is required.")]
    string DeviceToken);

public record ChangePasswordRequest(
    [property: Required(ErrorMessage = "Current password is required.")]
    string CurrentPassword,
    [property: Required(ErrorMessage = "New password is required.")]
    string NewPassword);

public record ForgotPasswordRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier);

public record VerifyResetCodeRequest(
    [property: Required(ErrorMessage = "Identifier is required.")]
    [property: MaxLength(256, ErrorMessage = "Identifier cannot exceed 256 characters.")]
    string Identifier,

    [property: Required(ErrorMessage = "OTP is required.")]
    [property: StringLength(6, MinimumLength = 6, ErrorMessage = "OTP must be exactly 6 digits.")]
    string Otp);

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

public record MfaVerifyRequest(
    [property: Required(ErrorMessage = "MfaToken is required.")]
    string MfaToken,

    [property: Required(ErrorMessage = "Code is required.")]
    [property: MinLength(6, ErrorMessage = "Code must be at least 6 characters.")]
    string Code);

public record MfaDisableRequest(
    [property: Required(ErrorMessage = "Code is required.")]
    string Code);

public record MfaEnableRequest(
    [property: Required(ErrorMessage = "Code is required.")]
    [property: MinLength(6, ErrorMessage = "Code must be at least 6 characters.")]
    string Code);

public record ConfirmEmailRequest(
    [property: Required(ErrorMessage = "Code is required.")]
    [property: StringLength(6, MinimumLength = 6, ErrorMessage = "Code must be exactly 6 digits.")]
    string Code);

public record NonceResponse(string Nonce);

public record GoogleTokenRequest(
    [property: Required(ErrorMessage = "IdToken is required.")]
    string IdToken);

public record AppleTokenRequest(
    [property: Required(ErrorMessage = "IdToken is required.")]
    string IdToken,
    [property: Required(ErrorMessage = "AuthorizationCode is required.")]
    string AuthorizationCode,
    [property: Required(ErrorMessage = "Nonce is required.")]
    string Nonce,
    string? FullName = null);

/// <summary>
/// Shows that the person asking to delete an account is its owner. The password if the account has one,
/// otherwise a new login with a linked Google or Apple account.
/// </summary>
public record AccountDeletionProof(string? Password = null, string? GoogleIdToken = null, AppleTokenRequest? Apple = null);

public record UnlinkSocialRequest(
    [property: Required(ErrorMessage = "Provider is required.")]
    string Provider);

public record ConfirmLinkRequest(
    [property: Required(ErrorMessage = "LinkToken is required.")]
    string LinkToken,
    [property: Required(ErrorMessage = "Password is required.")]
    string Password);

// --- Admin Requests ---

public record SetUserStatusRequest(bool IsActive);

public record UserRolesRequest(Guid RoleId, RoleAction Action);

public record CreateRoleRequest(string Name, string? Description);

public record CreatePermissionRequest(string Name, string? Description);
