using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

public class FacebookAuthProvider : IOAuthProvider
{
    private readonly AuthPackageOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public FacebookAuthProvider(IOptions<AuthPackageOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public string ProviderName => "Facebook";

    public string GetAuthorizationUrl(string state)
    {
        var scope = "email public_profile";
        var redirectUri = _options.OAuth.Facebook.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            if (string.IsNullOrEmpty(backendUrl))
                throw new InvalidOperationException(
                    "Facebook OAuth is enabled but neither AUTH_FACEBOOK_REDIRECT_URI nor AUTH_BACKEND_URL is set.");

            redirectUri = $"{backendUrl}/auth/facebook/callback";
        }

        return $"https://www.facebook.com/v25.0/dialog/oauth?client_id={_options.OAuth.Facebook.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&scope={Uri.EscapeDataString(scope)}&state={state}";
    }

    public async Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var client = _httpClientFactory.CreateClient();

        var redirectUri = _options.OAuth.Facebook.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            redirectUri = $"{backendUrl}/auth/facebook/callback";
        }

        var tokenUrl = $"https://graph.facebook.com/v25.0/oauth/access_token?client_id={_options.OAuth.Facebook.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&client_secret={_options.OAuth.Facebook.ClientSecret}&code={code}";

        var tokenResponse = await client.GetAsync(tokenUrl);

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Failed to exchange Facebook authorization code: {error}");
        }

        var tokens = await tokenResponse.Content.ReadFromJsonAsync<FacebookTokenResponse>();

        // Get user info
        var userInfoUrl = $"https://graph.facebook.com/me?fields=id,name,email&access_token={tokens!.AccessToken}";
        var userInfo = await client.GetFromJsonAsync<FacebookUserInfo>(userInfoUrl);

        return new SocialUserInfo
        {
            Provider = ProviderName,
            ProviderUserId = userInfo!.Id,
            Email = userInfo.Email, // Facebook does not say whether it is verified, so EmailVerified stays false
            FullName = userInfo.Name
        };
    }

    private class FacebookTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
    }

    private class FacebookUserInfo
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;
        [JsonPropertyName("email")]
        public string? Email { get; set; }
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
