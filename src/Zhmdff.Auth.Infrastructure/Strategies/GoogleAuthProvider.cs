using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

public class GoogleAuthProvider : I0AuthProvider
{
    private readonly AuthPackageOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public GoogleAuthProvider(IOptions<AuthPackageOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public string ProviderName => "Google";

    public string GetAuthorizationUrl(string state)
    {
        var scope = "openid email profile";
        var redirectUri = _options.Google.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            // Default to the backend callback endpoint. 
            // Note: If FrontendUrl is used here, it assumes the frontend proxies /auth to the backend
            // or that the backend is hosted at the same origin. 
            // For separate backend/frontend, AUTH_GOOGLE_REDIRECT_URI must be set to the backend's absolute URL.
            redirectUri = $"{_options.FrontendUrl.TrimEnd('/')}/auth/google/callback";
        }

        return $"https://accounts.google.com/o/oauth2/v2/auth?client_id={_options.Google.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&scope={Uri.EscapeDataString(scope)}&state={state}";
    }

    public async Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var client = _httpClientFactory.CreateClient();
        
        var redirectUri = _options.Google.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            redirectUri = $"{_options.FrontendUrl.TrimEnd('/')}/auth/google/callback";
        }

        var tokenResponse = await client.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", _options.Google.ClientId),
            new KeyValuePair<string, string>("client_secret", _options.Google.ClientSecret),
            new KeyValuePair<string, string>("redirect_uri", redirectUri),
            new KeyValuePair<string, string>("grant_type", "authorization_code")
        }));

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync();
            throw new Exception($"Failed to exchange Google code: {error}");
        }

        var tokens = await tokenResponse.Content.ReadFromJsonAsync<GoogleTokenResponse>();
        
        // Use access token to get user info
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        var userInfo = await client.GetFromJsonAsync<GoogleUserInfo>("https://www.googleapis.com/oauth2/v3/userinfo");

        return new SocialUserInfo
        {
            Provider = ProviderName,
            ProviderUserId = userInfo!.Sub,
            Email = userInfo.Email,
            FullName = userInfo.Name
        };
    }

    private class GoogleTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
    }

    private class GoogleUserInfo
    {
        [JsonPropertyName("sub")]
        public string Sub { get; set; } = string.Empty;
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
