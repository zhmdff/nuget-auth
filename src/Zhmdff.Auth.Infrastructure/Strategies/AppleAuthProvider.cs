using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;

namespace Zhmdff.Auth;

public class AppleAuthProvider : IOAuthProvider
{
    private readonly AuthPackageOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public AppleAuthProvider(IOptions<AuthPackageOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
    }

    public string ProviderName => "Apple";

    public string GetAuthorizationUrl(string state)
    {
        var scope = "name email";
        var redirectUri = _options.OAuth.Apple.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            if (string.IsNullOrEmpty(backendUrl))
                throw new InvalidOperationException(
                    "Apple OAuth is enabled but neither AUTH_APPLE_REDIRECT_URI nor AUTH_BACKEND_URL is set.");

            redirectUri = $"{backendUrl}/auth/apple/callback";
        }

        return $"https://appleid.apple.com/auth/authorize?client_id={_options.OAuth.Apple.ClientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&scope={Uri.EscapeDataString(scope)}&response_mode=form_post&state={state}";
    }

    public async Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var client = _httpClientFactory.CreateClient();

        var redirectUri = _options.OAuth.Apple.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
        {
            var backendUrl = _options.BackendUrl.TrimEnd('/');
            redirectUri = $"{backendUrl}/auth/apple/callback";
        }

        var clientSecret = CreateClientSecret();

        var tokenResponse = await client.PostAsync("https://appleid.apple.com/auth/token", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", _options.OAuth.Apple.ClientId),
            new KeyValuePair<string, string>("client_secret", clientSecret),
            new KeyValuePair<string, string>("redirect_uri", redirectUri),
            new KeyValuePair<string, string>("grant_type", "authorization_code")
        }));

        if (!tokenResponse.IsSuccessStatusCode)
        {
            var error = await tokenResponse.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Failed to exchange Apple authorization code: {error}");
        }

        var tokens = await tokenResponse.Content.ReadFromJsonAsync<AppleTokenResponse>();

        // Apple provides user info in the id_token
        var handler = new JwtSecurityTokenHandler();
        var idToken = handler.ReadJwtToken(tokens!.IdToken);

        var sub = idToken.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value;
        var email = idToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email)?.Value;

        // Note: Apple only sends 'user' object on the VERY FIRST login. 
        // Subsequent logins only have 'sub' and 'email' (if requested).
        // For a generic package, we rely on the id_token claims.

        return new SocialUserInfo
        {
            Provider = ProviderName,
            ProviderUserId = sub,
            Email = email,
            EmailVerified = string.Equals(idToken.Claims.FirstOrDefault(c => c.Type == "email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase),
            FullName = null // Full name is only available in the initial 'user' JSON object which is handled differently in form_post
        };
    }

    private string CreateClientSecret()
    {
        var handler = new JwtSecurityTokenHandler();
        var now = DateTime.UtcNow;

        var key = _options.OAuth.Apple.PrivateKey;
        if (key.Contains("BEGIN PRIVATE KEY"))
        {
            key = key.Replace("-----BEGIN PRIVATE KEY-----", "")
                     .Replace("-----END PRIVATE KEY-----", "")
                     .Replace("\n", "")
                     .Replace("\r", "")
                     .Trim();
        }

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(key), out _);

        var securityKey = new ECDsaSecurityKey(ecdsa) { KeyId = _options.OAuth.Apple.KeyId };
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.EcdsaSha256);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.OAuth.Apple.TeamId,
            Audience = "https://appleid.apple.com",
            Subject = new ClaimsIdentity(new[] { new Claim(JwtRegisteredClaimNames.Sub, _options.OAuth.Apple.ClientId) }),
            Expires = now.AddMinutes(5),
            IssuedAt = now,
            SigningCredentials = credentials
        };

        var token = handler.CreateToken(tokenDescriptor);
        return handler.WriteToken(token);
    }

    private class AppleTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
        [JsonPropertyName("id_token")]
        public string IdToken { get; set; } = string.Empty;
    }
}
