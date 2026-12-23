using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Zhmdff.Auth.Tests;

/// <summary>Signs ID tokens like Google and Apple do, and answers for Apple's token endpoint.</summary>
public sealed class SocialProviderFake : HttpMessageHandler, IHttpClientFactory
{
    public const string BundleId = "com.example.app";
    public const string GoogleAudience = "google-ios-client";
    private static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "test-key" };
    private static readonly RsaSecurityKey OtherKey = new(RSA.Create(2048)) { KeyId = "test-key" };
    private readonly ECDsa _appleKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    /// <summary>The user Apple names when a code is exchanged.</summary>
    public string AppleSub { get; set; } = "apple-1";
    public string AppleEmail { get; set; } = "apple@example.com";
    public bool AppleIsDown { get; set; }
    public List<(string Path, Dictionary<string, string> Form)> AppleRequests { get; } = new();

    public void Configure(AuthPackageOptions o)
    {
        o.OAuth.Enabled = true;
        o.OAuth.Google.Enabled = true;
        o.OAuth.Google.AllowedAudiences = new() { "google-web-client", GoogleAudience };
        o.OAuth.Apple.Enabled = true;
        o.OAuth.Apple.ClientId = "com.example.web";
        o.OAuth.Apple.NativeClientId = BundleId;
        o.OAuth.Apple.TeamId = "TEAM";
        o.OAuth.Apple.KeyId = "KEY";
        o.OAuth.Apple.RedirectUri = "https://api.test/auth/apple/callback";
        o.OAuth.Apple.PrivateKey = "-----BEGIN PRIVATE KEY-----\\n" + Convert.ToBase64String(_appleKey.ExportPkcs8PrivateKey()) + "\\n-----END PRIVATE KEY-----";
        o.OAuth.TokenEncryptionKey = Convert.ToBase64String(new byte[32]);
    }

    public void Register(IServiceCollection services)
    {
        var configuration = new OpenIdConnectConfiguration();
        configuration.SigningKeys.Add(Key);
        var keys = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        services.AddSingleton(new SocialIdTokenValidator(keys, keys, Microsoft.Extensions.Logging.Abstractions.NullLogger<SocialIdTokenValidator>.Instance));
        services.AddSingleton<IHttpClientFactory>(this);
    }

    public static string GoogleToken(string sub = "google-1", string email = "user@gmail.com", string audience = GoogleAudience,
        string issuer = "https://accounts.google.com", int expiresInMinutes = 60, bool wrongKey = false) =>
        CreateToken(issuer, audience, expiresInMinutes, wrongKey, new() { ["sub"] = sub, ["email"] = email, ["email_verified"] = true, ["name"] = "Google Name" });

    public string AppleToken(string? nonce, string? sub = null, string audience = BundleId) =>
        CreateToken("https://appleid.apple.com", audience, 10, false,
            new() { ["sub"] = sub ?? AppleSub, ["email"] = AppleEmail, ["email_verified"] = "true", ["nonce"] = nonce ?? "" });

    private static string CreateToken(string issuer, string audience, int expiresInMinutes, bool wrongKey, Dictionary<string, object> claims)
    {
        var expires = DateTime.UtcNow.AddMinutes(expiresInMinutes);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = expires.AddHours(-2),
            IssuedAt = expires.AddHours(-2),
            Expires = expires,
            Claims = claims,
            SigningCredentials = new SigningCredentials(wrongKey ? OtherKey : Key, SecurityAlgorithms.RsaSha256)
        });
    }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (AppleIsDown) throw new HttpRequestException("Apple is down");

        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        var form = body.Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => WebUtility.UrlDecode(p[1]));
        AppleRequests.Add((request.RequestUri!.AbsolutePath, form));

        // Apple checks the client secret: signed with the developer's key, for exactly this client ID.
        using var publicKey = ECDsa.Create(_appleKey.ExportParameters(false));
        new JwtSecurityTokenHandler().ValidateToken(form["client_secret"], new TokenValidationParameters
        {
            ValidIssuer = "TEAM",
            ValidAudience = "https://appleid.apple.com",
            IssuerSigningKey = new ECDsaSecurityKey(publicKey) { KeyId = "KEY", CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }
        }, out var secret);
        if (((JwtSecurityToken)secret).Subject != form["client_id"]) return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("invalid_client") };

        var answer = request.RequestUri.AbsolutePath == "/auth/token"
            ? JsonSerializer.Serialize(new { access_token = "a", id_token = AppleToken(null, audience: form["client_id"]), refresh_token = "refresh-" + form["code"] })
            : "";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
    }
}
