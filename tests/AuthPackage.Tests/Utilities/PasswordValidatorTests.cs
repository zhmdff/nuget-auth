using Zhmdff.Auth;
using Xunit;

namespace Zhmdff.Auth.Tests.Utilities;

public class PasswordValidatorTests
{
    private static PasswordOptions DefaultOptions() => new()
    {
        MinLength = 8,
        RequireUppercase = false,
        RequireLowercase = false,
        RequireDigit = false,
        RequireSpecialChar = false
    };

    private static PasswordOptions StrictOptions() => new()
    {
        MinLength = 8,
        RequireUppercase = true,
        RequireLowercase = true,
        RequireDigit = true,
        RequireSpecialChar = false
    };

    [Fact]
    public void Validate_ValidPassword_ReturnsNull()
    {
        var result = PasswordValidator.Validate("password", DefaultOptions());
        Assert.Null(result);
    }

    [Fact]
    public void Validate_EmptyPassword_ReturnsError()
    {
        var result = PasswordValidator.Validate("", DefaultOptions());
        Assert.NotNull(result);
        Assert.Contains("required", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_TooShort_ReturnsError()
    {
        var result = PasswordValidator.Validate("Ab1", DefaultOptions());
        Assert.NotNull(result);
        Assert.Contains("at least 8", result);
    }

    [Fact]
    public void Validate_NoUppercase_ReturnsError()
    {
        var result = PasswordValidator.Validate("lowercase1", StrictOptions());
        Assert.NotNull(result);
        Assert.Contains("uppercase", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_NoLowercase_ReturnsError()
    {
        var result = PasswordValidator.Validate("UPPERCASE1", StrictOptions());
        Assert.NotNull(result);
        Assert.Contains("lowercase", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_NoDigit_ReturnsError()
    {
        var result = PasswordValidator.Validate("NoDigitsHere", StrictOptions());
        Assert.NotNull(result);
        Assert.Contains("digit", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_SpecialCharRequired_NoSpecialChar_ReturnsError()
    {
        var options = StrictOptions();
        options.RequireSpecialChar = true;

        var result = PasswordValidator.Validate("StrongPass1", options);
        Assert.NotNull(result);
        Assert.Contains("special", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_SpecialCharRequired_HasSpecialChar_ReturnsNull()
    {
        var options = StrictOptions();
        options.RequireSpecialChar = true;

        var result = PasswordValidator.Validate("StrongPass1!", options);
        Assert.Null(result);
    }

    [Fact]
    public void Validate_RelaxedOptions_AcceptsSimplePassword()
    {
        var options = new PasswordOptions
        {
            MinLength = 4,
            RequireUppercase = false,
            RequireLowercase = false,
            RequireDigit = false,
            RequireSpecialChar = false
        };

        var result = PasswordValidator.Validate("test", options);
        Assert.Null(result);
    }
}
