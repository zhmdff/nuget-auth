using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class AppleAuthProvider : IOAuthProvider
{
    private readonly AuthPackageOptions _options;
    private readonly AppleTokenClient _tokenClient;

    public AppleAuthProvider(IOptions<AuthPackageOptions> options, AppleTokenClient tokenClient)
    {
        _options = options.Value;
        _tokenClient = tokenClient;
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

    public Task<SocialUserInfo> ExchangeCodeAsync(string code)
    {
        var redirectUri = _options.OAuth.Apple.RedirectUri;
        if (string.IsNullOrEmpty(redirectUri))
            redirectUri = $"{_options.BackendUrl.TrimEnd('/')}/auth/apple/callback";

        return _tokenClient.ExchangeCodeAsync(code, _options.OAuth.Apple.ClientId, redirectUri);
    }
}
