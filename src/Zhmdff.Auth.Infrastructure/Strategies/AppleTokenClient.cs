using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Zhmdff.Auth;

/// <summary>Talks to Apple's token endpoint. The client ID is the Services ID on the web and the bundle ID in the iOS app.</summary>
public class AppleTokenClient
{
    private readonly AppleOAuthOptions _apple;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ProviderTokenProtector _protector;

    public AppleTokenClient(IOptions<AuthPackageOptions> options, IHttpClientFactory httpClientFactory, ProviderTokenProtector protector)
    {
        _apple = options.Value.OAuth.Apple;
        _httpClientFactory = httpClientFactory;
        _protector = protector;
    }

    /// <summary>Exchanges an authorization code. Leave <paramref name="redirectUri"/> out for a code from the iOS app.</summary>
    public async Task<SocialUserInfo> ExchangeCodeAsync(string code, string clientId, string? redirectUri = null)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["client_id"] = clientId,
            ["client_secret"] = CreateClientSecret(clientId),
        };
        if (redirectUri != null) form["redirect_uri"] = redirectUri;

        using var response = await _httpClientFactory.CreateClient().PostAsync("https://appleid.apple.com/auth/token", new FormUrlEncodedContent(form));
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Failed to exchange Apple authorization code: {await response.Content.ReadAsStringAsync()}");

        var tokens = await response.Content.ReadFromJsonAsync<AppleTokenResponse>();
        // Comes straight from Apple over TLS, so the signature needs no check here.
        var idToken = new JwtSecurityTokenHandler().ReadJwtToken(tokens!.IdToken);
        return CreateUser(idToken.Claims, _protector.Protect(tokens.RefreshToken), clientId);
    }

    /// <summary>Ends the user's Apple login for this app, so it disappears from their Apple ID settings.</summary>
    public async Task RevokeAsync(string protectedRefreshToken, string clientId)
    {
        using var response = await _httpClientFactory.CreateClient().PostAsync("https://appleid.apple.com/auth/revoke", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = CreateClientSecret(clientId),
            ["token"] = _protector.Unprotect(protectedRefreshToken),
            ["token_type_hint"] = "refresh_token",
        }));
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Apple refused to revoke the token: {await response.Content.ReadAsStringAsync()}");
    }

    internal static SocialUserInfo CreateUser(IEnumerable<Claim> claims, string? protectedRefreshToken = null, string? clientId = null)
    {
        var values = claims.ToLookup(c => c.Type, c => c.Value);
        return new SocialUserInfo
        {
            Provider = "Apple",
            ProviderUserId = values["sub"].First(),
            Email = values["email"].FirstOrDefault(),
            EmailVerified = string.Equals(values["email_verified"].FirstOrDefault(), "true", StringComparison.OrdinalIgnoreCase),
            ProtectedRefreshToken = protectedRefreshToken,
            ClientId = protectedRefreshToken == null ? null : clientId,
        };
    }

    private string CreateClientSecret(string clientId)
    {
        var key = _apple.PrivateKey
            .Replace("-----BEGIN PRIVATE KEY-----", "")
            .Replace("-----END PRIVATE KEY-----", "")
            .Replace("\\n", "") // line breaks written as text, as in many .env files
            .Replace("\n", "")
            .Replace("\r", "")
            .Trim();

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(key), out _);

        // Not cached: the default factory would keep the disposed key and use it again for the next secret.
        var securityKey = new ECDsaSecurityKey(ecdsa)
        {
            KeyId = _apple.KeyId,
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
        };

        var now = DateTime.UtcNow;
        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _apple.TeamId,
            Audience = "https://appleid.apple.com",
            Subject = new ClaimsIdentity(new[] { new Claim(JwtRegisteredClaimNames.Sub, clientId) }),
            Expires = now.AddMinutes(5),
            IssuedAt = now,
            SigningCredentials = new SigningCredentials(securityKey, SecurityAlgorithms.EcdsaSha256)
        }));
    }

    private class AppleTokenResponse
    {
        [JsonPropertyName("id_token")]
        public string IdToken { get; set; } = string.Empty;
        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }
    }
}
