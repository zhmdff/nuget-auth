using Microsoft.Extensions.Configuration;
using Xunit;

namespace Zhmdff.Auth.Tests.Configuration;

public class AuthPackageOptionsTests
{
    [Fact]
    public void BindFromEnvironment_SetsSameSiteToLax_InDevelopment()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?> {
            {"ASPNETCORE_ENVIRONMENT", "Development"}
        };
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();
        var options = new AuthPackageOptions();

        // Act
        AuthPackageOptions.BindFromEnvironment(options, config);

        // Assert
        Assert.Equal("Lax", options.Cookie.SameSite);
    }

    [Fact]
    public void BindFromEnvironment_SetsSameSiteToNone_InProduction()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?> {
            {"ASPNETCORE_ENVIRONMENT", "Production"}
        };
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();
        var options = new AuthPackageOptions();

        // Act
        AuthPackageOptions.BindFromEnvironment(options, config);

        // Assert
        Assert.Equal("None", options.Cookie.SameSite);
    }

    [Fact]
    public void BindFromEnvironment_OverridesSameSite_WhenExplicitlyConfigured()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?> {
            {"ASPNETCORE_ENVIRONMENT", "Development"},
            {"AUTH_COOKIE_SAME_SITE", "Strict"}
        };
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();
        var options = new AuthPackageOptions();

        // Act
        AuthPackageOptions.BindFromEnvironment(options, config);

        // Assert
        Assert.Equal("Strict", options.Cookie.SameSite);
    }
}
