using Zhmdff.Auth;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class TestUser : BaseAuthUser { }

public class OtpTests
{
    [Fact]
    public void GenerateOtp_Returns6Digits()
    {
        var otp = OtpHelper.GenerateOtp();
        
        Assert.NotNull(otp);
        Assert.Equal(6, otp.Length);
        Assert.True(int.TryParse(otp, out _));
    }

    [Fact]
    public void GenerateOtp_ProducesDifferentValues()
    {
        var otp1 = OtpHelper.GenerateOtp();
        var otp2 = OtpHelper.GenerateOtp();
        
        Assert.NotEqual(otp1, otp2);
    }

    [Theory]
    [InlineData("123456")]
    [InlineData("000000")]
    [InlineData("999999")]
    public void HashOtp_IsDeterministic(string otp)
    {
        var hash1 = OtpHelper.HashOtp(otp, "salt123");
        var hash2 = OtpHelper.HashOtp(otp, "salt123");
        
        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length); // SHA-256 hex is 64 chars
    }

    [Fact]
    public void HashOtp_DifferentInputs_ProduceDifferentHashes()
    {
        var hash1 = OtpHelper.HashOtp("111111", "salt123");
        var hash2 = OtpHelper.HashOtp("222222", "salt123");
        
        Assert.NotEqual(hash1, hash2);
    }
}
