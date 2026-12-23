using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Net.Http.Headers;

namespace Zhmdff.Auth;

public class GitHubAuthProvider : IOAuthProvider
{
    private readonly AuthPackageOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public GitHubAuthProvider(IOptions<AuthPackageOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public string ProviderName => "GitHub";

    public string GetAuthorizationUrl(string state)
    {
        var scope = "user:email";
        var redirectUri = _options.OAuth.GitHub.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            if (string.IsNullOrEmpty(backendUrl))
                throw new InvalidOperationException(
                    "GitHub OAuth is enabled but neither AUTH_GITHUB_REDIRECT_URI nor AUTH_BACKEND_URL is set.");

            redirectUri = $"{backendUrl}/auth/github/callback";
        }

        return $"https://github.com/login/oauth/authorize?client_id={_options.OAuth.GitHub.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&scope={Uri.EscapeDataString(scope)}&state={state}";
    }

    public async Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var redirectUri = _options.OAuth.GitHub.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            redirectUri = $"{backendUrl}/auth/github/callback";
        }

        var tokenResponse = await client.PostAsync("https://github.com/login/oauth/access_token", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", _options.OAuth.GitHub.ClientId),
            new KeyValuePair<string, string>("client_secret", _options.OAuth.GitHub.ClientSecret),
            new KeyValuePair<string, string>("redirect_uri", redirectUri)
        }));

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Failed to exchange GitHub authorization code: {error}");
        }

        var tokens = await tokenResponse.Content.ReadFromJsonAsync<GitHubTokenResponse>();
        if (string.IsNullOrEmpty(tokens?.AccessToken))
            throw new InvalidOperationException("GitHub OAuth returned no access token.");

        // Get user info
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Zhmdff.Auth", "1.0"));

        var userInfo = await client.GetFromJsonAsync<GitHubUserInfo>("https://api.github.com/user");

        // The profile may have no public email, and only this list says whether an email is verified.
        var emails = await client.GetFromJsonAsync<List<GitHubEmail>>("https://api.github.com/user/emails") ?? new();
        var email = userInfo?.Email;
        if (string.IsNullOrEmpty(email))
        {
            email = emails.FirstOrDefault(e => e.Primary && e.Verified)?.Email
                    ?? emails.FirstOrDefault(e => e.Primary)?.Email
                    ?? emails.FirstOrDefault()?.Email;
        }

        return new SocialUserInfo
        {
            Provider = ProviderName,
            ProviderUserId = userInfo!.Id.ToString(),
            Email = email,
            EmailVerified = emails.Any(e => e.Verified && string.Equals(e.Email, email, StringComparison.OrdinalIgnoreCase)),
            FullName = userInfo.Name ?? userInfo.Login
        };
    }

    private class GitHubTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
    }

    private class GitHubUserInfo
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }
        [JsonPropertyName("login")]
        public string Login { get; set; } = string.Empty;
        [JsonPropertyName("email")]
        public string? Email { get; set; }
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    private class GitHubEmail
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
        [JsonPropertyName("primary")]
        public bool Primary { get; set; }
        [JsonPropertyName("verified")]
        public bool Verified { get; set; }
    }
}
