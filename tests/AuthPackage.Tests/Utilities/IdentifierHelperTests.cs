using Xunit;
using AuthPackage.Core.Utilities;

namespace AuthPackage.Tests.Utilities;

public class IdentifierHelperTests
{
    [Theory]
    [InlineData("+1234567890", true)]
    [InlineData("1234567", true)]
    [InlineData("+994-50-123-45-67", true)]
    [InlineData("123456", false)]    // too short
    [InlineData("abc", false)]
    [InlineData("user@email.com", false)]
    [InlineData("john_doe", false)]
    public void IsPhoneNumber_DetectsCorrectly(string input, bool expected)
    {
        Assert.Equal(expected, IdentifierHelper.IsPhoneNumber(input));
    }

    [Theory]
    [InlineData("+994-50-123-45-67", "+994501234567")]
    [InlineData("1234567890", "1234567890")]
    [InlineData("+1 (555) 123-4567", "+15551234567")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void NormalizePhone_NormalizesCorrectly(string? input, string? expected)
    {
        Assert.Equal(expected, IdentifierHelper.NormalizePhone(input));
    }
}
