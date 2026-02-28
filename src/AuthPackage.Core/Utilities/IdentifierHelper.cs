namespace AuthPackage.Core.Utilities;

/// <summary>
/// Shared utility methods for identifier detection and normalization.
/// Eliminates duplication between AuthService and UserRepository.
/// </summary>
public static class IdentifierHelper
{
    /// <summary>
    /// Determines if the given string looks like a phone number.
    /// A phone number has 7+ digits after stripping +, -, and spaces.
    /// </summary>
    public static bool IsPhoneNumber(string s)
    {
        var stripped = s.Replace("+", "").Replace("-", "").Replace(" ", "");
        return stripped.Length >= 7 && stripped.All(char.IsDigit);
    }

    /// <summary>
    /// Normalizes a phone number by stripping all non-digit characters except leading +.
    /// Returns null if input is null, whitespace, or results in an empty string.
    /// </summary>
    public static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var result = new System.Text.StringBuilder();
        foreach (var c in phone)
        {
            if (c == '+' || char.IsDigit(c)) result.Append(c);
        }
        var normalized = result.ToString();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }
}
