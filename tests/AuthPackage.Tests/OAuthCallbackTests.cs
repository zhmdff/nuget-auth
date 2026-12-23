using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests;

public class OAuthCallbackTests
{
    private const string Email = "user@example.com";

    [Fact]
    public async Task ExistingEmail_RedirectsWithALinkTokenAfterTheHash_ThatLinksTheAccount()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email);

        var location = await host.WebLoginAsync();

        Assert.Equal("?error=link_required&provider=Google", location.Query);
        Assert.StartsWith("#link_token=", location.Fragment);
        Assert.EndsWith("&email=user%40example.com", location.Fragment);
        Assert.DoesNotContain("google-1", location.ToString());

        var token = location.Fragment["#link_token=".Length..].Split('&')[0];
        var response = await host.Client.PostAsJsonAsync("/auth/confirm-link", new { LinkToken = token, SqliteAuthHost.Password });

        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        Assert.DoesNotContain("google-1", body);
        Assert.Equal(1, await host.DbAsync(db => db.UserSocialAccounts.CountAsync()));
    }

    [Fact]
    public async Task TwoFactorUser_RedirectsWithAnMfaTokenAfterTheHash()
    {
        await using var host = new HttpAuthHost();
        await host.CreateUserAsync(Email, u =>
        {
            u.TwoFactorEnabled = true;
            u.SocialAccounts.Add(new UserSocialAccount { Provider = "Google", ProviderUserId = "google-1" });
        });

        var location = await host.WebLoginAsync(returnUrl: "/done?a=1#old");

        Assert.Equal("?a=1&error=mfa_required", location.Query);
        Assert.StartsWith("#mfa_token=", location.Fragment);
        Assert.DoesNotContain("old", location.Fragment);
    }

    [Theory]
    [InlineData("/login?a=1", "https://app.example.com/login?a=1")]
    [InlineData("https://app.example.com/x", "https://app.example.com/x")]
    [InlineData("https://evil.example/x", "https://app.example.com")]
    [InlineData("//evil.example/x", "https://app.example.com")]
    [InlineData("/\\evil.example/x", "https://app.example.com")]
    [InlineData("login", "https://app.example.com")]
    [InlineData("/login", "/login", "")]
    [InlineData("/\t/evil.example/x", "/", "")]
    [InlineData("//evil.example/x", "/", "")]
    [InlineData("/\\evil.example/x", "/", "")]
    public void ReturnUrl_StaysOnTheFrontend(string returnUrl, string expected, string frontendUrl = "https://app.example.com/") =>
        Assert.Equal(expected, AuthEndpointExtensions.GetFinalRedirectUrl(returnUrl, new AuthPackageOptions { FrontendUrl = frontendUrl }));

    [Fact]
    public async Task LinkSocialRoute_IsGone()
    {
        await using var host = new HttpAuthHost();
        var response = await host.Client.PostAsJsonAsync("/auth/link-social", new { Provider = "Google", ProviderUserId = "x" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
