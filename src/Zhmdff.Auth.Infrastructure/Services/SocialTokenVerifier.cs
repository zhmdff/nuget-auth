using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class SocialTokenVerifier : ISocialTokenVerifier
{
    private const string NoncePurpose = "nonce";
    private static readonly TimeSpan NonceLife = TimeSpan.FromMinutes(10);

    private readonly SocialIdTokenValidator _validator;
    private readonly AppleTokenClient _appleClient;
    private readonly IOneTimeTicketStore _tickets;
    private readonly OAuthOptions _options;
    private readonly ILogger<SocialTokenVerifier> _logger;

    public SocialTokenVerifier(
        SocialIdTokenValidator validator,
        AppleTokenClient appleClient,
        IOneTimeTicketStore tickets,
        IOptions<AuthPackageOptions> options,
        ILogger<SocialTokenVerifier> logger)
    {
        _validator = validator;
        _appleClient = appleClient;
        _tickets = tickets;
        _options = options.Value.OAuth;
        _logger = logger;
    }

    public async Task<SocialUserInfo?> VerifyGoogleAsync(string? idToken)
    {
        var identity = await _validator.ValidateGoogleAsync(idToken, _options.Google.AllowedAudiences);
        var sub = identity?.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(sub)) return null;

        var email = identity!.FindFirst("email")?.Value;
        var emailVerified = string.Equals(identity.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase);
        return new SocialUserInfo
        {
            Provider = "Google",
            ProviderUserId = sub,
            Email = email,
            EmailVerified = GoogleAuthProvider.IsCurrentOwner(emailVerified, email, identity.FindFirst("hd")?.Value),
            FullName = identity.FindFirst("name")?.Value
        };
    }

    public Task<string> CreateNonceAsync() => _tickets.CreateAsync(NoncePurpose, "issued", NonceLife);

    public async Task<SocialUserInfo?> VerifyAppleAsync(AppleTokenRequest request)
    {
        var bundleId = _options.Apple.NativeClientId;
        var identity = await _validator.ValidateAppleAsync(request.IdToken, bundleId);
        var sub = identity?.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(request.AuthorizationCode)) return null;

        // The nonce ties the token to a request made to this server, so a copied token is useless.
        if (string.IsNullOrEmpty(request.Nonce) || identity!.FindFirst("nonce")?.Value != request.Nonce) return null;
        if (await _tickets.ReadAsync<string>(NoncePurpose, request.Nonce) == null) return null;
        await _tickets.RemoveAsync(NoncePurpose, request.Nonce);

        try
        {
            var user = await _appleClient.ExchangeCodeAsync(request.AuthorizationCode, bundleId);
            if (user.ProviderUserId != sub) return null;
            user.FullName = request.FullName; // Apple tells it to the app only, on the first login
            return user;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Apple did not accept the authorization code");
            return null;
        }
    }
}
