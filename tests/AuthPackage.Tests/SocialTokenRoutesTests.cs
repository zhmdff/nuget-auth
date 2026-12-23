using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests;

public sealed class SocialTokenRoutesTests : IAsyncDisposable
{
    private readonly SocialProviderFake _fake = new();
    private readonly HttpAuthHost _host;

    public SocialTokenRoutesTests() => _host = new HttpAuthHost(_fake.Configure, _fake.Register);

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private async Task<AuthResult> PostAsync(string path, object body, string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        var response = await _host.Client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refresh-", text); // Apple's token never leaves the server
        var result = JsonSerializer.Deserialize<AuthResult>(text)!;
        Assert.Equal(result.Success ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        return result;
    }

    private async Task<string> GetNonceAsync()
    {
        var response = await _host.Client.PostAsync("/auth/nonce", null);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("Nonce").GetString()!;
    }

    private Task<AuthResult> GoogleAsync(string idToken) => PostAsync("/auth/google/token", new { IdToken = idToken });

    private Task<AuthResult> AppleAsync(string nonce, string? idToken = null, string code = "c1", string? fullName = null) =>
        PostAsync("/auth/apple/token", new { IdToken = idToken ?? _fake.AppleToken(nonce), AuthorizationCode = code, Nonce = nonce, FullName = fullName });

    [Fact]
    public async Task Google_LogsInANewUser_AndFindsThemAgain()
    {
        var first = await GoogleAsync(SocialProviderFake.GoogleToken());
        var second = await GoogleAsync(SocialProviderFake.GoogleToken(audience: "google-web-client", issuer: "accounts.google.com"));

        Assert.True(first.Success, first.ErrorMessage);
        Assert.NotNull(first.RefreshToken);
        Assert.Equal("Google Name", first.User!.FullName);
        Assert.True(first.User.EmailConfirmed);
        Assert.Equal(first.User.Id, second.User!.Id);
    }

    [Fact]
    public async Task Google_AddressOutsideGmail_IsNotConfirmed() =>
        Assert.False((await GoogleAsync(SocialProviderFake.GoogleToken(email: "me@example.com"))).User!.EmailConfirmed);

    public static IEnumerable<object[]> BadTokens() => new[]
    {
        new object[] { "wrong audience", SocialProviderFake.GoogleToken(audience: "another-app") },
        new object[] { "wrong issuer", SocialProviderFake.GoogleToken(issuer: "https://evil.test") },
        new object[] { "Apple's issuer", SocialProviderFake.GoogleToken(issuer: "https://appleid.apple.com") },
        new object[] { "expired", SocialProviderFake.GoogleToken(expiresInMinutes: -5) },
        new object[] { "signed by someone else", SocialProviderFake.GoogleToken(wrongKey: true) },
        new object[] { "changed after signing", Tamper(SocialProviderFake.GoogleToken()) },
        new object[] { "no signature", Unsigned(SocialProviderFake.GoogleToken()) },
        new object[] { "not a token", "abc" },
        new object[] { "empty", "" },
    };

    private static string Tamper(string token)
    {
        var parts = token.Split('.');
        var payload = Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Decode(parts[1]).Replace("google-1", "google-2");
        return $"{parts[0]}.{Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(payload)}.{parts[2]}";
    }

    private static string Unsigned(string token) =>
        $"{Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode("{\"alg\":\"none\"}")}.{token.Split('.')[1]}.";

    [Fact]
    public async Task Google_RefusesEveryBadToken()
    {
        foreach (var bad in BadTokens())
        {
            var result = await GoogleAsync((string)bad[1]);
            Assert.False(result.Success, (string)bad[0]);
            Assert.Null(result.AccessToken);
        }
        Assert.Equal(0, await _host.DbAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Google_ExistingEmail_AsksForThePassword_AndTheTokenLinks()
    {
        await _host.CreateUserAsync("user@gmail.com");

        var login = await GoogleAsync(SocialProviderFake.GoogleToken());
        Assert.True(login.LinkRequired);

        var linked = await PostAsync("/auth/confirm-link", new { login.LinkToken, SqliteAuthHost.Password });
        Assert.True(linked.Success, linked.ErrorMessage);
        Assert.True((await GoogleAsync(SocialProviderFake.GoogleToken())).Success);
    }

    [Fact]
    public async Task Apple_LogsIn_ExchangesTheCodeForTheApp_AndKeepsTheTokenEncrypted()
    {
        var result = await AppleAsync(await GetNonceAsync(), fullName: "Ay Tac");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("Ay Tac", result.User!.FullName);
        var exchange = Assert.Single(_fake.AppleRequests).Form;
        Assert.Equal(SocialProviderFake.BundleId, exchange["client_id"]);
        Assert.False(exchange.ContainsKey("redirect_uri"));

        var stored = await _host.DbAsync(db => db.UserSocialAccounts.AsNoTracking().SingleAsync());
        Assert.Equal(SocialProviderFake.BundleId, stored.ProviderClientId);
        Assert.NotNull(stored.ProviderRefreshToken);
        Assert.DoesNotContain("refresh-", stored.ProviderRefreshToken);
    }

    [Fact]
    public async Task Apple_SecondLogin_KeepsTheNewestToken_AndTheName()
    {
        await AppleAsync(await GetNonceAsync(), code: "c1", fullName: "Ay Tac");
        var before = await _host.DbAsync(db => db.UserSocialAccounts.Select(s => s.ProviderRefreshToken).SingleAsync());

        var second = await AppleAsync(await GetNonceAsync(), code: "c2", fullName: "Someone Else");

        Assert.Equal("Ay Tac", second.User!.FullName);
        Assert.NotEqual(before, await _host.DbAsync(db => db.UserSocialAccounts.Select(s => s.ProviderRefreshToken).SingleAsync()));
    }

    [Fact]
    public async Task Apple_RefusesUsedUnknownAndWrongNonces()
    {
        var nonce = await GetNonceAsync();
        Assert.True((await AppleAsync(nonce)).Success);
        Assert.False((await AppleAsync(nonce)).Success);                                       // used
        Assert.False((await AppleAsync("made-up")).Success);                                   // not from this server
        var fresh = await GetNonceAsync();
        Assert.False((await AppleAsync(fresh, _fake.AppleToken("another-nonce"))).Success);     // token made for another request
        Assert.False((await AppleAsync("", _fake.AppleToken(""))).Success);
    }

    [Fact]
    public async Task Apple_RefusesATokenForTheWebsite_AndACodeOfAnotherUser()
    {
        var nonce = await GetNonceAsync();
        Assert.False((await AppleAsync(nonce, _fake.AppleToken(nonce, audience: "com.example.web"))).Success);

        nonce = await GetNonceAsync();
        Assert.False((await AppleAsync(nonce, _fake.AppleToken(nonce, sub: "victim"))).Success); // the code belongs to apple-1
        Assert.Equal(0, await _host.DbAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Link_NeedsLogin_AndAddsBothProviders()
    {
        await _host.CreateUserAsync("me@example.com");
        var login = await PostAsync("/auth/login", new { Identifier = "me@example.com", SqliteAuthHost.Password });
        var anonymous = await _host.Client.PostAsJsonAsync("/auth/link/google", new { IdToken = SocialProviderFake.GoogleToken() });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        Assert.True((await PostAsync("/auth/link/google", new { IdToken = SocialProviderFake.GoogleToken() }, login.AccessToken)).Success);
        var nonce = await GetNonceAsync();
        var apple = await PostAsync("/auth/link/apple", new { IdToken = _fake.AppleToken(nonce), AuthorizationCode = "c", Nonce = nonce }, login.AccessToken);

        Assert.True(apple.Success, apple.ErrorMessage);
        Assert.Equal(2, apple.User!.SocialAccounts.Count);
        Assert.Equal(login.User!.Id, (await GoogleAsync(SocialProviderFake.GoogleToken())).User!.Id);
    }

    [Fact]
    public async Task PhoneRoutes_AreOff_WithoutTheirSettings()
    {
        await using var host = new HttpAuthHost();
        foreach (var path in new[] { "/auth/google/token", "/auth/apple/token", "/auth/nonce", "/auth/link/google" })
            Assert.Equal(HttpStatusCode.NotFound, (await host.Client.PostAsJsonAsync(path, new { IdToken = "x" })).StatusCode);
    }

    // ---- Apple in the browser (form_post)

    private async Task<HttpResponseMessage> AppleCallbackAsync(string? user)
    {
        _host.Social = new SocialUserInfo { Provider = "Apple", ProviderUserId = "apple-web", Email = "web@example.com", EmailVerified = true };
        var start = await _host.Client.GetAsync("/auth/apple?returnUrl=/done");
        var state = Uri.UnescapeDataString(start.Headers.Location!.Query["?state=".Length..]);
        var form = new Dictionary<string, string> { ["code"] = "c", ["state"] = state };
        if (user != null) form["user"] = user;
        return await _host.Client.PostAsync("/auth/apple/callback", new FormUrlEncodedContent(form));
    }

    [Theory]
    [InlineData("""{"name":{"firstName":"Ay","lastName":"Tac"},"email":"evil@example.com"}""", "Ay Tac")]
    [InlineData("""{"name":{"firstName":"Ay"}}""", "Ay")]
    [InlineData("""{"email":"x@example.com"}""", null)]
    [InlineData("not json", null)]
    [InlineData(null, null)]
    public async Task AppleWeb_AcceptsTheFormPost_AndReadsTheName(string? userField, string? expectedName)
    {
        var response = await AppleCallbackAsync(userField);

        Assert.Equal("https://app.test/done", response.Headers.Location!.ToString());
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("auth_refresh="));
        var user = await _host.DbAsync(db => db.Users.SingleAsync());
        Assert.Equal(expectedName, user.FullName);
        Assert.Equal("web@example.com", user.Email);
    }
}
