using Xunit;
using AuthPackage.Core.Utilities;
using AuthPackage.Core.Interfaces;

namespace AuthPackage.Tests.Utilities;

public class InputValidatorTests
{
    // ── RegisterRequest ──────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidRegisterRequest_ReturnsNull()
    {
        var req = new RegisterRequest("user@example.com", "StrongPass1");
        var result = InputValidator.Validate(req);
        Assert.Null(result);
    }

    [Fact]
    public void Validate_EmptyIdentifier_ReturnsError()
    {
        var req = new RegisterRequest("", "StrongPass1");
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
        Assert.True(result.ContainsKey("Identifier") || result.ContainsKey(string.Empty));
    }

    [Fact]
    public void Validate_EmptyPassword_ReturnsError()
    {
        var req = new RegisterRequest("user@example.com", "");
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
        Assert.True(result.ContainsKey("Password") || result.ContainsKey(string.Empty));
    }

    [Fact]
    public void Validate_OversizedIdentifier_ReturnsError()
    {
        var req = new RegisterRequest(new string('a', 300), "StrongPass1");
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
    }

    [Fact]
    public void Validate_OversizedPassword_ReturnsError()
    {
        var req = new RegisterRequest("user@example.com", new string('a', 129));
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
    }

    [Fact]
    public void Validate_InvalidEmailFormat_ReturnsError()
    {
        var req = new RegisterRequest("user@example.com", "StrongPass1", Email: "not-an-email");
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
    }

    // ── LoginRequest ──────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidLoginRequest_ReturnsNull()
    {
        var req = new LoginRequest("user@example.com", "StrongPass1");
        var result = InputValidator.Validate(req);
        Assert.Null(result);
    }

    [Fact]
    public void Validate_EmptyLoginIdentifier_ReturnsError()
    {
        var req = new LoginRequest("", "StrongPass1");
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
    }

    [Fact]
    public void Validate_OversizedLoginPassword_ReturnsError()
    {
        var req = new LoginRequest("user@example.com", new string('x', 200));
        var result = InputValidator.Validate(req);
        Assert.NotNull(result);
    }
}
