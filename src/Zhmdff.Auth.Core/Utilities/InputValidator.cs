using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Linq;

namespace Zhmdff.Auth;

/// <summary>
/// Validates objects decorated with DataAnnotations attributes.
/// Used by Minimal API endpoints to enforce DTO-level input validation
/// before requests reach AuthService.
/// </summary>
public static class InputValidator
{
    /// <summary>
    /// Validates the given object using DataAnnotations.
    /// Returns null if valid; otherwise returns a dictionary of field → error messages.
    /// </summary>
    public static bool IsValidEmail(string email) =>
        new EmailAddressAttribute().IsValid(email);

    public static bool IsValidUsername(string username) =>
        !string.IsNullOrWhiteSpace(username) && username.Length >= 3 && username.All(char.IsLetterOrDigit);

    public static Dictionary<string, string[]>? Validate<T>(T obj) where T : notnull
    {
        var context = new ValidationContext(obj);
        var results = new List<ValidationResult>();

        bool isValid = Validator.TryValidateObject(obj, context, results, validateAllProperties: true);

        if (isValid)
            return null;

        return results
            .GroupBy(r => r.MemberNames.FirstOrDefault() ?? string.Empty)
            .ToDictionary(
                g => g.Key,
                g => g.Select(r => r.ErrorMessage ?? "Invalid value.").ToArray());
    }
}
