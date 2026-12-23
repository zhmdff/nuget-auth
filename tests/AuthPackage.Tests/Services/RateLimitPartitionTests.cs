#if NET7_0_OR_GREATER
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class RateLimitPartitionTests
{
    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Jwt:SecretKey"] = new string('k', 48),
            ["Auth:Jwt:Issuer"] = "test",
            ["Auth:Jwt:Audience"] = "test",
            ["Auth:Database:Provider"] = "sqlite",
            ["Auth:Database:ConnectionString"] = "Data Source=:memory:",
        });
        builder.Services.AddAuthPackageInternal<ZhmdffAuthUser>(builder.Configuration, o =>
        {
            o.RateLimit.EnableRateLimiting = true;
            o.RateLimit.PermitLimit = 2;
            o.SuperAdmin.CreateIfNotExists = false;
        });
        // Only the HTTP pipeline is under test; the package's background services need a database.
        foreach (var hosted in builder.Services.Where(s =>
                     s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService) &&
                     s.ImplementationType?.Namespace == "Zhmdff.Auth").ToList())
            builder.Services.Remove(hosted);

        var app = builder.Build();
        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["X-Test-Ip"].ToString());
            return next(context);
        });
        app.UseAuthPackageInternal<ZhmdffAuthUser>();
        app.MapAuthEndpointsInternal<ZhmdffAuthUser>();
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient client, string ip, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-Test-Ip", ip);
        return (await client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Limit_IsCountedPerIpAndRoute()
    {
        await using var app = await StartAsync();
        var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "10.0.0.1", "/auth/logout"));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "10.0.0.1", "/auth/logout"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await PostAsync(client, "10.0.0.1", "/auth/logout"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await PostAsync(client, "10.0.0.1", "/AUTH/Logout"));

        Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "10.0.0.2", "/auth/logout"));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(client, "10.0.0.1", "/auth/refresh")); // reached the handler
    }
}
#endif
