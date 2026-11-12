using Xunit;

namespace Zhmdff.Auth.Tests.Services;

// Guards every place that would otherwise skip rate limiting silently on net6.
public class RateLimitSupportTests
{
    private static AuthPackageOptions Opts(bool enabled)
    {
        var o = new AuthPackageOptions();
        o.RateLimit.EnableRateLimiting = enabled;
        return o;
    }

#if NET6_0
    [Fact]
    public void Net6_EnsureSupported_Enabled_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => RateLimitSupport.EnsureSupported(Opts(true)));
        Assert.Contains("AUTH_RATELIMIT_ENABLED", ex.Message);
    }

    [Fact]
    public void Net6_EnsureSupported_Disabled_DoesNotThrow() => RateLimitSupport.EnsureSupported(Opts(false));
#else
    [Fact]
    public void Net8_EnsureSupported_IsNoOp() => RateLimitSupport.EnsureSupported(Opts(true));
#endif
}
