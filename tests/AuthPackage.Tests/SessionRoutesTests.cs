using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Zhmdff.Auth.Tests;

public class SessionRoutesTests
{
    private const string Email = "user@example.com";
    private const string CookieName = "auth_refresh";

    private static async Task<(HttpResponseMessage Response, AuthResult? Result)> PostAsync(
        HttpAuthHost host, string path, object? body, bool mobile = false, string? cookie = null, string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = body == null ? null : JsonContent.Create(body) };
        if (mobile) request.Headers.Add("X-Auth-Client", "mobile");
        if (cookie != null) request.Headers.Add("Cookie", $"{CookieName}={cookie}");
        if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        var response = await host.Client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return (response, text.Length == 0 ? null : System.Text.Json.JsonSerializer.Deserialize<AuthResult>(text));
    }

    private static string? RefreshCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(c => c.StartsWith(CookieName + "="))?[(CookieName.Length + 1)..].Split(';')[0]
            : null;

    private static object LoginBody => new { Identifier = Email, SqliteAuthHost.Password };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Mobile_NeverGetsACookie_AndLogoutEndsTheSession(bool useCookies)
    {
        await using var host = new HttpAuthHost(o => o.Cookie.UseCookies = useCookies);
        await host.CreateUserAsync(Email);

        var login = await PostAsync(host, "/auth/login", LoginBody, mobile: true);
        Assert.False(login.Response.Headers.Contains("Set-Cookie"));

        var refresh = await PostAsync(host, "/auth/refresh", new { login.Result!.RefreshToken }, mobile: true);
        Assert.True(refresh.Result!.Success, refresh.Result.ErrorMessage);
        Assert.False(refresh.Response.Headers.Contains("Set-Cookie"));

        var logout = await PostAsync(host, "/auth/logout", new { refresh.Result.RefreshToken }, mobile: true);
        Assert.True(logout.Response.IsSuccessStatusCode);
        Assert.False(logout.Response.Headers.Contains("Set-Cookie"));

        Assert.False((await PostAsync(host, "/auth/refresh", new { refresh.Result.RefreshToken }, mobile: true)).Response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Mobile_IgnoresAnOldCookie()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email);
        var login = await PostAsync(host, "/auth/login", LoginBody, mobile: true);

        var refresh = await PostAsync(host, "/auth/refresh", new { login.Result!.RefreshToken }, mobile: true, cookie: "an-old-token");

        Assert.True(refresh.Response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Browser_LogsInRefreshesAndLogsOut_WithTheCookie()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email);

        var first = RefreshCookie((await PostAsync(host, "/auth/login", LoginBody)).Response);
        Assert.False(string.IsNullOrEmpty(first));
        // The cookie wins over the body, as before.
        var second = RefreshCookie((await PostAsync(host, "/auth/refresh", new { RefreshToken = "wrong" }, cookie: first)).Response);
        Assert.False(string.IsNullOrEmpty(second));

        var logout = await PostAsync(host, "/auth/logout", null, cookie: second);

        Assert.Equal("", RefreshCookie(logout.Response));
        Assert.False((await PostAsync(host, "/auth/refresh", null, cookie: second)).Response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Browser_CanLogOutWithTheTokenInTheBody()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email);
        var login = await PostAsync(host, "/auth/login", LoginBody);

        await PostAsync(host, "/auth/logout", new { login.Result!.RefreshToken });

        Assert.False((await PostAsync(host, "/auth/refresh", new { login.Result.RefreshToken })).Response.IsSuccessStatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NewUser_CanRefreshRightAfterRegistering(bool mobile)
    {
        await using var host = new HttpAuthHost();

        var register = await PostAsync(host, "/auth/register", LoginBody, mobile);
        Assert.True(register.Result!.Success, register.Result.ErrorMessage);
        Assert.NotNull(register.Result.AccessToken);

        var refresh = mobile
            ? await PostAsync(host, "/auth/refresh", new { register.Result.RefreshToken }, mobile: true)
            : await PostAsync(host, "/auth/refresh", null, cookie: RefreshCookie(register.Response));
        Assert.True(refresh.Response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task EmailRoutes_NeedLogin_AndConfirm()
    {
        var mail = new SqliteAuthHost.CapturingMailSender();
        await using var host = new HttpAuthHost(o => o.EmailConfirmation.Enabled = true, s => s.AddScoped<IMailSender>(_ => mail));
        var register = await PostAsync(host, "/auth/register", LoginBody);
        var code = mail.Codes.Single();

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await PostAsync(host, "/auth/email/confirm", new { Code = code })).Response.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await PostAsync(host, "/auth/email/send-code", null)).Response.StatusCode);

        var confirm = await PostAsync(host, "/auth/email/confirm", new { Code = code }, bearer: register.Result!.AccessToken);
        Assert.True(confirm.Result!.User!.EmailConfirmed);
    }

    [Fact]
    public async Task LoggedInCaller_WhoCreatesAUser_GetsNoSessionForThatUser()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email);
        var admin = await PostAsync(host, "/auth/login", LoginBody);

        var created = await PostAsync(host, "/auth/register", new { Identifier = "new@example.com", SqliteAuthHost.Password }, bearer: admin.Result!.AccessToken);

        Assert.True(created.Result!.Success, created.Result.ErrorMessage);
        Assert.Equal("new@example.com", created.Result.User!.Email);
        Assert.Null(created.Result.AccessToken);
        Assert.Null(created.Result.RefreshToken);
        Assert.Null(RefreshCookie(created.Response));
    }
}
