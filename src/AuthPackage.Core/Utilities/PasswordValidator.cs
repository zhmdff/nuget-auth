using AuthPackage.Core.Options;

namespace AuthPackage.Core.Utilities;

/// <summary>
/// Validates password strength against configurable rules.
/// Used by AuthService during registration and password change.
/// </summary>
public static class PasswordValidator
{
    /// <summary>
    /// Validates the given password against the configured password options.
    /// Returns null if valid, or an error message string if invalid.
    /// </summary>
    public static string? Validate(string password, PasswordOptions options)
    {
        if (string.IsNullOrEmpty(password))
            return "Password is required.";

        if (password.Length < options.MinLength)
            return $"Password must be at least {options.MinLength} characters.";

        if (options.RequireUppercase && !password.Any(char.IsUpper))
            return "Password must contain at least one uppercase letter.";

        if (options.RequireLowercase && !password.Any(char.IsLower))
            return "Password must contain at least one lowercase letter.";

        if (options.RequireDigit && !password.Any(char.IsDigit))
            return "Password must contain at least one digit.";

        if (options.RequireSpecialChar && password.All(char.IsLetterOrDigit))
            return "Password must contain at least one special character.";

        return null;
    }
}
