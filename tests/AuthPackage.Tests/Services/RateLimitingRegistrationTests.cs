using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class RateLimitingRegistrationTests
{
    private static IServiceCollection Register(bool enableRateLimiting)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Jwt:SecretKey"] = new string('k', 48),
            ["Auth:Jwt:Issuer"] = "test",
            ["Auth:Jwt:Audience"] = "test",
            ["Auth:Database:Provider"] = "sqlite",
            ["Auth:Database:ConnectionString"] = "Data Source=:memory:",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthPackageInternal<ZhmdffAuthUser>(config, o => o.RateLimit.EnableRateLimiting = enableRateLimiting);
        return services;
    }

#if NET6_0
    [Fact]
    public void Net6_Enabled_ThrowsWithActionableMessage()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Register(true));
        Assert.Contains("Auth:RateLimit:EnableRateLimiting", ex.Message);
        Assert.Contains("AUTH_RATELIMIT_ENABLED", ex.Message);
    }

    [Fact]
    public void Net6_Disabled_DoesNotThrow() => Register(false);
#else
    [Fact]
    public void Net8_Enabled_RegistersWithoutThrowing() => Register(true);
#endif
}
