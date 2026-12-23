using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

public class GoogleAuthProvider : IOAuthProvider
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
        // OAuth redirect must point to the backend's own /auth/google/callback endpoint.
        // Priority: explicit RedirectUri > BackendUrl + /auth/google/callback
        var redirectUri = _options.OAuth.Google.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            if (string.IsNullOrEmpty(backendUrl))
                throw new InvalidOperationException(
                    "Google OAuth is enabled but neither AUTH_GOOGLE_REDIRECT_URI nor AUTH_BACKEND_URL is set. " +
                    "Set AUTH_GOOGLE_REDIRECT_URI to your backend's callback URL (e.g. https://api.example.com/auth/google/callback), " +
                    "or set AUTH_BACKEND_URL to your backend's base URL (e.g. https://api.example.com).");

            redirectUri = $"{backendUrl}/auth/google/callback";
        }

        return $"https://accounts.google.com/o/oauth2/v2/auth?client_id={_options.OAuth.Google.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&scope={Uri.EscapeDataString(scope)}&state={Uri.EscapeDataString(state)}";
    }

    public async Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var client = _httpClientFactory.CreateClient();

        // Must match the redirect_uri used in GetAuthorizationUrl
        var redirectUri = _options.OAuth.Google.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            redirectUri = $"{backendUrl}/auth/google/callback";
        }

        var tokenResponse = await client.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", _options.OAuth.Google.ClientId),
            new KeyValuePair<string, string>("client_secret", _options.OAuth.Google.ClientSecret),
            new KeyValuePair<string, string>("redirect_uri", redirectUri),
            new KeyValuePair<string, string>("grant_type", "authorization_code")
        }));

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Failed to exchange Google authorization code: {error}");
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
            EmailVerified = IsCurrentOwner(userInfo.EmailVerified, userInfo.Email, userInfo.HostedDomain),
            FullName = userInfo.Name
        };
    }

    /// <summary>
    /// Google runs the mailbox only for gmail.com and for Workspace domains (hd). For any other address
    /// email_verified can be years old, so the address may belong to someone else now.
    /// </summary>
    internal static bool IsCurrentOwner(bool emailVerified, string? email, string? hostedDomain) =>
        emailVerified && email != null &&
        (email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(hostedDomain));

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
        public string? Email { get; set; }
        [JsonPropertyName("email_verified")]
        public bool EmailVerified { get; set; }
        [JsonPropertyName("hd")]
        public string? HostedDomain { get; set; }
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
