using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zhmdff.Auth.Tests;

/// <summary>The package's real routes on an in-memory server with a SQLite file. Google and Apple answer with <see cref="Social"/>.</summary>
public sealed class HttpAuthHost : IAsyncDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"auth_{Guid.NewGuid():N}.db");
    private readonly WebApplication _app;

    public HttpClient Client { get; }
    public SocialUserInfo Social { get; set; } = new() { Provider = "Google", ProviderUserId = "google-1", Email = "user@example.com" };

    public HttpAuthHost(Action<AuthPackageOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Jwt:SecretKey"] = new string('k', 48),
            ["Auth:Jwt:Issuer"] = "test",
            ["Auth:Jwt:Audience"] = "test",
            ["Auth:Database:Provider"] = "sqlite",
            ["Auth:Database:ConnectionString"] = $"Data Source={_dbPath}",
            ["Auth:FrontendUrl"] = "https://app.test",
        });
        services?.Invoke(builder.Services);
        builder.Services.AddScoped<IOAuthProvider>(_ => new FakeProvider("Google", this));
        builder.Services.AddScoped<IOAuthProvider>(_ => new FakeProvider("Apple", this));
        builder.Services.AddAuthPackageInternal<ZhmdffAuthUser>(builder.Configuration, o =>
        {
            o.Password.BcryptWorkFactor = 4;
            o.SuperAdmin.CreateIfNotExists = false;
            o.OAuth.Enabled = true;
            o.OAuth.Google.Enabled = true;
            o.OAuth.Google.ClientId = o.OAuth.Google.ClientSecret = o.OAuth.Google.RedirectUri = "test";
            configure?.Invoke(o);
        });
        // These tests drive the routes only; the background services would write to the same SQLite file.
        foreach (var hosted in builder.Services.Where(s =>
                     s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService) &&
                     s.ImplementationType?.Namespace == "Zhmdff.Auth").ToList())
            builder.Services.Remove(hosted);

        _app = builder.Build();
        using (var scope = _app.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<AuthDbContext<ZhmdffAuthUser>>().Database.EnsureCreated();
        _app.UseAuthPackageInternal<ZhmdffAuthUser>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapAuthEndpointsInternal<ZhmdffAuthUser>();
        _app.MapAdminEndpoints<ZhmdffAuthUser>();
        _app.StartAsync().GetAwaiter().GetResult();
        Client = _app.GetTestClient();
    }

    public async Task<T> CallAsync<T>(Func<IAuthService<ZhmdffAuthUser>, Task<T>> call)
    {
        using var scope = _app.Services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<IAuthService<ZhmdffAuthUser>>());
    }

    public async Task<T> DbAsync<T>(Func<AuthDbContext<ZhmdffAuthUser>, Task<T>> call)
    {
        using var scope = _app.Services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<AuthDbContext<ZhmdffAuthUser>>());
    }

    public Task<ZhmdffAuthUser> CreateUserAsync(string email, Action<ZhmdffAuthUser>? configure = null) =>
        DbAsync(db => SqliteAuthHost.AddUserAsync(db, email, configure));

    /// <summary>Runs the browser login up to the callback's redirect.</summary>
    public async Task<Uri> WebLoginAsync(string provider = "google", string returnUrl = "/done")
    {
        var start = await Client.GetAsync($"/auth/{provider}?returnUrl={Uri.EscapeDataString(returnUrl)}");
        var state = start.Headers.Location!.Query["?state=".Length..];
        var callback = await Client.GetAsync($"/auth/{provider}/callback?code=c&state={state}");
        return callback.Headers.Location!;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    private sealed class FakeProvider : IOAuthProvider
    {
        private readonly HttpAuthHost _host;
        public FakeProvider(string name, HttpAuthHost host) => (ProviderName, _host) = (name, host);
        public string ProviderName { get; }
        public string GetAuthorizationUrl(string state) => $"https://provider.test/?state={Uri.EscapeDataString(state)}";
        public Task<SocialUserInfo> ExchangeCodeAsync(string code) => Task.FromResult(_host.Social);
    }
}
