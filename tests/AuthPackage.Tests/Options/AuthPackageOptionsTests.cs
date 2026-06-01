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

    [Fact]
    public void RoleOptions_DefaultEnablePermissionCaching_IsTrue()
    {
        var opts = new RoleOptions();
        Assert.True(opts.EnablePermissionCaching);
    }

    [Fact]
    public void RoleOptions_DefaultPermissionCacheMinutes_IsFive()
    {
        var opts = new RoleOptions();
        Assert.Equal(5, opts.PermissionCacheMinutes);
    }

    [Fact]
    public void OAuthCallbackPaths_DefaultGooglePath_IsGoogleCallback()
    {
        var opts = new OAuthCallbackPaths();
        Assert.Equal("google/callback", opts.Google);
    }

    [Fact]
    public void OAuthCallbackPaths_DefaultGitHubPath_IsGitHubCallback()
    {
        var opts = new OAuthCallbackPaths();
        Assert.Equal("github/callback", opts.GitHub);
    }

    [Fact]
    public void AuditOptions_DefaultEnableBatchLogging_IsTrue()
    {
        var opts = new AuditOptions();
        Assert.True(opts.EnableBatchLogging);
    }

    [Fact]
    public void AuditOptions_DefaultBatchSize_Is100()
    {
        var opts = new AuditOptions();
        Assert.Equal(100, opts.BatchSize);
    }

    [Fact]
    public void AuditOptions_DefaultFlushIntervalSeconds_Is5()
    {
        var opts = new AuditOptions();
        Assert.Equal(5, opts.FlushIntervalSeconds);
    }
}
