using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Zhmdff.Auth;

/// <summary>Checks signature, issuer, audience and expiry. Singleton, so Google's and Apple's public keys stay cached.</summary>
public class SocialIdTokenValidator
{
    private readonly BaseConfigurationManager _google;
    private readonly BaseConfigurationManager _apple;
    private readonly ILogger<SocialIdTokenValidator> _logger;

    public SocialIdTokenValidator(ILogger<SocialIdTokenValidator> logger) : this(
        Keys("https://accounts.google.com/.well-known/openid-configuration"),
        Keys("https://appleid.apple.com/.well-known/openid-configuration"),
        logger)
    {
    }

    internal SocialIdTokenValidator(BaseConfigurationManager google, BaseConfigurationManager apple, ILogger<SocialIdTokenValidator> logger)
    {
        _logger = logger;
        _google = google;
        _apple = apple;
    }

    private static ConfigurationManager<OpenIdConnectConfiguration> Keys(string url) =>
        new(url, new OpenIdConnectConfigurationRetriever(), new HttpDocumentRetriever());

    public Task<ClaimsIdentity?> ValidateGoogleAsync(string? idToken, IReadOnlyCollection<string> audiences) =>
        ValidateAsync(_google, idToken, audiences, "https://accounts.google.com", "accounts.google.com");

    public Task<ClaimsIdentity?> ValidateAppleAsync(string? idToken, string audience) =>
        ValidateAsync(_apple, idToken, new[] { audience }, "https://appleid.apple.com");

    private async Task<ClaimsIdentity?> ValidateAsync(
        BaseConfigurationManager keys, string? idToken, IReadOnlyCollection<string> audiences, params string[] issuers)
    {
        if (string.IsNullOrEmpty(idToken) || audiences.Count == 0 || audiences.Any(string.IsNullOrWhiteSpace)) return null;

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ConfigurationManager = keys, // fetches new keys by itself when a token is signed with one it does not know
            ValidIssuers = issuers,
            ValidAudiences = audiences,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            ClockSkew = TimeSpan.FromMinutes(2)
        });
        if (result.IsValid) return result.ClaimsIdentity;

        // Also covers a wrong audience in the settings and a server that cannot reach the provider.
        _logger.LogWarning("ID token from {Issuer} refused: {Reason}", issuers[0], result.Exception?.Message);
        return null;
    }
}
