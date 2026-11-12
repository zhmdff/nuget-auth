using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

// MapGroupCompat is MapGroup on net7+ and a shim on net6; same contract on both.
public class EndpointGroupTests : IAsyncLifetime
{
    private IWebHost _host = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = new WebHostBuilder()
            .UseTestServer()
            .ConfigureServices(s =>
            {
                s.AddRouting();
                s.AddAuthentication("Bearer").AddJwtBearer("Bearer", _ => { });
                s.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(e =>
                {
                    e.MapGet("/open", () => Results.Ok("open"));
                    var anon = e.MapGroupCompat("/auth").WithMetadata(new AllowAnonymousAttribute());
                    anon.MapGet("/ping", () => Results.Ok("pong"));
                    var authed = e.MapGroupCompat("/admin").RequireAuthorization();
                    authed.MapGet("/ping", () => Results.Ok("pong"));
                });
            }).Build();
        await _host.StartAsync();
        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync() { _client.Dispose(); await _host.StopAsync(); _host.Dispose(); }

    [Fact]
    public async Task Group_AppliesPrefix()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/auth/ping")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await _client.GetAsync("/ping")).StatusCode); // fallback policy turns unmatched into 401, so "not mapped at root" = not 200
    }

    [Fact]
    public async Task Group_AllowAnonymous_IsApplied_AndUngroupedStaysProtectedByFallback()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/auth/ping")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/open")).StatusCode);
    }

    [Fact]
    public async Task Group_RequireAuthorization_IsApplied()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/admin/ping")).StatusCode);
    }
}
