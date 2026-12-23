using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Zhmdff.Auth.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Replace DB with In-Memory
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AuthDbContext<ZhmdffAuthUser>>));
            if (descriptor != null) services.Remove(descriptor);
#if NET9_0_OR_GREATER
            // Since EF Core 9 the provider choice is a registration of its own.
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<AuthDbContext<ZhmdffAuthUser>>>();
#endif

            services.AddDbContext<AuthDbContext<ZhmdffAuthUser>>(options =>
            {
                options.UseInMemoryDatabase("InMemoryDbForTesting")
                       .ConfigureWarnings(x => x.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning));
            });
        });

        return base.CreateHost(builder);
    }
}

public class AuthIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task Register_ValidRequest_ReturnsSuccess()
    {
        // Arrange
        var request = new RegisterRequest(
            Identifier: "test@example.com",
            Password: "Password123!",
            FullName: "Test User"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/auth/register", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AuthResult>();
        Assert.True(result!.Success);
        Assert.Equal("test@example.com", result.User!.Email);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokens()
    {
        // Arrange
        var reg = new RegisterRequest("login@example.com", "Password123!", "Login User");
        await _client.PostAsJsonAsync("/auth/register", reg);

        var login = new LoginRequest("login@example.com", "Password123!");

        // Act
        var response = await _client.PostAsJsonAsync("/auth/login", login);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AuthResult>();
        Assert.True(result!.Success);
        Assert.NotNull(result.AccessToken);
    }

    [Fact]
    public async Task MfaSetup_AuthenticatedUser_ReturnsSecret()
    {
        // Arrange: Register & Login to get token
        var reg = new RegisterRequest("mfa@example.com", "Password123!", "MFA User");
        await _client.PostAsJsonAsync("/auth/register", reg);

        var login = new LoginRequest("mfa@example.com", "Password123!");
        var loginResp = await _client.PostAsJsonAsync("/auth/login", login);
        var loginResult = await loginResp.Content.ReadFromJsonAsync<AuthResult>();
        
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.AccessToken);

        // Act
        var response = await _client.PostAsync("/auth/mfa/setup", null);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<TwoFactorSetupResult>();
        Assert.True(result!.Success);
        Assert.NotNull(result.SharedKey);
        Assert.NotNull(result.QrCodeUri);
    }
}
