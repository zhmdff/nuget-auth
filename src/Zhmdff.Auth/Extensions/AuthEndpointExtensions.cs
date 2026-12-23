using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace Zhmdff.Auth;

public static class AuthEndpointExtensions
{
    public static IEndpointRouteBuilder MapAuthEndpointsInternal<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroupCompat("/auth").WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());

        AuthPackageOptions options;
        using (var scope = endpoints.ServiceProvider.CreateScope())
        {
            options = scope.ServiceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;
        }

#if NET7_0_OR_GREATER
        if (options.RateLimit.EnableRateLimiting) group.RequireRateLimiting("AuthPolicy");
#else
        RateLimitSupport.EnsureSupported(options);
#endif

        var authGroup = endpoints.MapGroupCompat("/auth").RequireAuthorization();

        MapIdentityEndpoints<TUser>(group);
        MapDeviceTrustEndpoints<TUser>(group, options);
        MapPasswordManagementEndpoints<TUser>(group, authGroup, options);
        MapMfaEndpoints<TUser>(group, authGroup);
        MapSocialAuthEndpoints<TUser>(group, options);
        MapSocialTokenEndpoints<TUser>(group, authGroup, options);

        return endpoints;
    }

    private static void MapIdentityEndpoints<TUser>(IEndpointRouteBuilder group)
        where TUser : BaseAuthUser, new()
    {
        group.MapPost("/register", HandleRegister<TUser>);
        group.MapPost("/login", HandleLogin<TUser>);
        group.MapPost("/refresh", HandleRefresh<TUser>);
        group.MapPost("/logout", HandleLogout<TUser>);
        group.MapPost("/confirm-link", HandleConfirmSocialLink<TUser>);
    }

    private static void MapDeviceTrustEndpoints<TUser>(IEndpointRouteBuilder group, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        if (!options.DeviceTrust.Enabled) return;

        group.MapPost("/device/login", HandleDeviceLogin<TUser>);
        group.MapPost("/device/forget", HandleDeviceForget<TUser>);
    }

    private static async Task<IResult> HandleDeviceLogin<TUser>(DeviceTokenRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.RedeemDeviceTrustTokenAsync(request.DeviceToken, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleDeviceForget<TUser>(DeviceTokenRequest request, IAuthService<TUser> authService)
        where TUser : BaseAuthUser, new()
    {
        await authService.ForgetDeviceTrustTokenAsync(request.DeviceToken);
        return Results.Ok();
    }

    private static void MapPasswordManagementEndpoints<TUser>(IEndpointRouteBuilder group, IEndpointRouteBuilder authGroup, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        authGroup.MapPost("/change-password", HandleChangePassword<TUser>);
        authGroup.MapPut("/profile", HandleUpdateProfile<TUser>);
        authGroup.MapPost("/unlink-social", HandleUnlinkSocial<TUser>);

        if (options.EmailConfirmation.Enabled)
        {
            authGroup.MapPost("/email/send-code", HandleSendEmailCode<TUser>);
            authGroup.MapPost("/email/confirm", HandleConfirmEmail<TUser>);
        }

        if (options.PasswordReset.Enabled)
        {
            group.MapPost("/forgot-password", async (ForgotPasswordRequest request, IAuthService<TUser> authService, HttpContext context) =>
                Results.Ok(await authService.ForgotPasswordAsync(request, GetMetadata(context))));
            group.MapPost("/verify-reset-code", HandleVerifyResetCode<TUser>);
            group.MapPost("/reset-password", HandleResetPassword<TUser>);
        }
    }

    private static void MapMfaEndpoints<TUser>(IEndpointRouteBuilder group, IEndpointRouteBuilder authGroup)
        where TUser : BaseAuthUser, new()
    {
        authGroup.MapPost("/mfa/setup", HandleMfaSetup<TUser>);
        authGroup.MapPost("/mfa/enable", HandleMfaEnable<TUser>);
        authGroup.MapPost("/mfa/disable", HandleMfaDisable<TUser>);
        group.MapPost("/mfa/verify", HandleMfaVerify<TUser>);
    }

    /// <summary>For phone apps: the provider's own login window gives the app an ID token, without a browser redirect.</summary>
    private static void MapSocialTokenEndpoints<TUser>(IEndpointRouteBuilder group, IEndpointRouteBuilder authGroup, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        if (options.OAuth.Enabled && options.OAuth.Google.Enabled && options.OAuth.Google.AllowedAudiences.Any())
        {
            group.MapPost("/google/token", async (GoogleTokenRequest request, ISocialTokenVerifier verifier, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt) =>
                await LoginWithSocialToken(await verifier.VerifyGoogleAsync(request.IdToken), authService, context, opt));
            authGroup.MapPost("/link/google", async (GoogleTokenRequest request, ISocialTokenVerifier verifier, IAuthService<TUser> authService, HttpContext context) =>
                await LinkSocialToken(await verifier.VerifyGoogleAsync(request.IdToken), authService, context));
        }

        if (options.OAuth.Enabled && options.OAuth.Apple.Enabled && !string.IsNullOrWhiteSpace(options.OAuth.Apple.NativeClientId))
        {
            group.MapPost("/nonce", async (ISocialTokenVerifier verifier) => Results.Ok(new NonceResponse(await verifier.CreateNonceAsync())));
            group.MapPost("/apple/token", async (AppleTokenRequest request, ISocialTokenVerifier verifier, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt) =>
                await LoginWithSocialToken(await verifier.VerifyAppleAsync(request), authService, context, opt));
            authGroup.MapPost("/link/apple", async (AppleTokenRequest request, ISocialTokenVerifier verifier, IAuthService<TUser> authService, HttpContext context) =>
                await LinkSocialToken(await verifier.VerifyAppleAsync(request), authService, context));
        }
    }

    private static IResult InvalidSocialToken() =>
        Results.BadRequest(new AuthResult { Success = false, ErrorMessage = "The login with this provider could not be verified." });

    private static async Task<IResult> LoginWithSocialToken<TUser>(SocialUserInfo? social, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        if (social == null) return InvalidSocialToken();

        var result = await authService.SocialLoginAsync(social, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> LinkSocialToken<TUser>(SocialUserInfo? social, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        if (social == null) return InvalidSocialToken();
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.LinkSocialAccountAsync(guid, social, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static void MapSocialAuthEndpoints<TUser>(IEndpointRouteBuilder group, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        if (!options.OAuth.Enabled) return;

        var providers = new[] { "Google", "GitHub", "Facebook", "Apple" };

        foreach (var providerName in providers)
        {
            var providerEnabled = providerName switch
            {
                "Google"   => options.OAuth.Google.Enabled,
                "GitHub"   => options.OAuth.GitHub.Enabled,
                "Facebook" => options.OAuth.Facebook.Enabled,
                "Apple"    => options.OAuth.Apple.Enabled,
                _          => false
            };

            if (!providerEnabled) continue;

            var lowerName = providerName.ToLowerInvariant();

            var callbackPath = providerName switch
            {
                "Google"   => options.OAuth.CallbackPaths.Google,
                "GitHub"   => options.OAuth.CallbackPaths.GitHub,
                "Facebook" => options.OAuth.CallbackPaths.Facebook,
                "Apple"    => options.OAuth.CallbackPaths.Apple,
                _          => $"{lowerName}/callback"
            };

            // Initiation: generate a random state nonce, store returnUrl in cache, redirect to provider
            group.MapGet($"/{lowerName}", async (
                string? returnUrl,
                HttpContext context,
                IDistributedCache cache,
                IOptions<AuthPackageOptions> opt) =>
            {
                // Hex and not base64: providers put it in URLs, where a '+' comes back as a space.
                var state = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                var entry = System.Text.Json.JsonSerializer.Serialize(new
                {
                    returnUrl = returnUrl ?? "",
                    provider = providerName,
                    createdAt = DateTime.UtcNow
                });

                await cache.SetStringAsync($"oauth:state:{state}", entry,
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                    });

                var p = context.RequestServices.GetServices<IOAuthProvider>()
                              .First(x => x.ProviderName == providerName);
                return Results.Redirect(p.GetAuthorizationUrl(state));
            });

            // Callback: validate state, exchange code, issue tokens
            // Apple posts a form when the name or email is requested; the others redirect with a query.
            var callbackMethod = providerName == "Apple" ? HttpMethods.Post : HttpMethods.Get;
            group.MapMethods($"/{callbackPath}", new[] { callbackMethod }, async (
                IAuthService<TUser> authService,
                HttpContext context,
                IOptions<AuthPackageOptions> opt,
                IDistributedCache cache) =>
            {
                try
                {
                    string? code = context.Request.Query["code"], state = context.Request.Query["state"], appleUser = null;
                    if (context.Request.HasFormContentType)
                    {
                        var form = await context.Request.ReadFormAsync();
                        (code, state, appleUser) = (form["code"], form["state"], form["user"]);
                    }

                    // Validate state (CSRF protection)
                    if (string.IsNullOrEmpty(state))
                        return OAuthRedirect(null, "invalid_state", opt.Value);

                    var stateJson = await cache.GetStringAsync($"oauth:state:{state}");
                    if (stateJson == null)
                        return OAuthRedirect(null, "invalid_state", opt.Value);

                    await cache.RemoveAsync($"oauth:state:{state}"); // one-time use

                    var stateData = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(stateJson);
                    var storedReturnUrl = stateData.GetProperty("returnUrl").GetString();

                    if (string.IsNullOrEmpty(code))
                        return OAuthRedirect(storedReturnUrl, "missing_code", opt.Value);

                    var p = context.RequestServices.GetServices<IOAuthProvider>()
                                  .First(x => x.ProviderName == providerName);
                    var socialUser = await p.ExchangeCodeAsync(code);
                    socialUser.FullName ??= ReadAppleName(appleUser);
                    var authResult = await authService.SocialLoginAsync(socialUser, GetMetadata(context), context.User);

                    if (!authResult.Success)
                    {
                        if (authResult.LinkRequired)
                            return OAuthRedirect(storedReturnUrl, "link_required", opt.Value,
                                $"&provider={Uri.EscapeDataString(socialUser.Provider)}",
                                $"link_token={authResult.LinkToken}&email={Uri.EscapeDataString(authResult.Email ?? "")}");
                        return OAuthRedirect(storedReturnUrl, "login_failed", opt.Value);
                    }

                    if (authResult.RequiresTwoFactor)
                        return OAuthRedirect(storedReturnUrl, "mfa_required", opt.Value, fragment: $"mfa_token={authResult.MfaToken}");

                    if (UsesCookies(context, opt.Value) && authResult.RefreshToken != null)
                        AppendRefreshTokenCookie(context, authResult.RefreshToken, opt.Value);

                    return Results.Redirect(GetFinalRedirectUrl(storedReturnUrl, opt.Value));
                }
                catch (Exception)
                {
                    return OAuthRedirect(null, "social_auth_error", opt.Value);
                }
            });
        }
    }

    /// <summary>The "user" field that Apple sends on the first login only. Browsers can change it, so nothing but the name is used.</summary>
    internal static string? ReadAppleName(string? userJson)
    {
        if (string.IsNullOrEmpty(userJson)) return null;
        try
        {
            using var json = System.Text.Json.JsonDocument.Parse(userJson);
            var name = json.RootElement.GetProperty("name");
            string? Part(string key) => name.TryGetProperty(key, out var part) ? part.GetString() : null;
            var fullName = $"{Part("firstName")} {Part("lastName")}".Trim();
            return fullName.Length == 0 ? null : fullName;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null; // a missing name must not stop the login
        }
    }

    private static async Task<IResult> HandleMfaSetup<TUser>(IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.SetupTwoFactorAsync(guid, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleMfaEnable<TUser>(MfaEnableRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.EnableTwoFactorAsync(guid, request.Code, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleMfaDisable<TUser>(MfaDisableRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.DisableTwoFactorAsync(guid, request.Code, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleMfaVerify<TUser>(MfaVerifyRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.VerifyTwoFactorAsync(request.MfaToken, request.Code, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleRegister<TUser>(RegisterRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.RegisterAsync(request, GetMetadata(context), context.User);
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleLogin<TUser>(LoginRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.LoginAsync(request, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleRefresh<TUser>(IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var refreshToken = await ExtractRefreshTokenAsync(context, opt.Value);
        if (string.IsNullOrEmpty(refreshToken)) return Results.BadRequest(new { error = "Refresh token missing" });

        var result = await authService.RefreshTokenAsync(refreshToken, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleLogout<TUser>(IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var refreshToken = await ExtractRefreshTokenAsync(context, opt.Value);
        if (UsesCookies(context, opt.Value)) DeleteRefreshTokenCookie(context, opt.Value);

        if (!string.IsNullOrEmpty(refreshToken)) await authService.LogoutAsync(refreshToken);
        return Results.Ok();
    }

    private static async Task<IResult> HandleChangePassword<TUser>(ChangePasswordRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.ChangePasswordAsync(guid, request.CurrentPassword, request.NewPassword, GetMetadata(context));
        return result.Success ? Results.Ok() : Results.BadRequest(new { error = result.ErrorMessage });
    }

    private static async Task<IResult> HandleUpdateProfile<TUser>(UpdateProfileRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.UpdateProfileAsync(guid, request, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleConfirmSocialLink<TUser>(ConfirmLinkRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.ConfirmSocialLinkAsync(request, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (UsesCookies(context, opt.Value) && result.RefreshToken != null)
            AppendRefreshTokenCookie(context, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleUnlinkSocial<TUser>(UnlinkSocialRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.UnlinkSocialAccountAsync(guid, request.Provider, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleSendEmailCode<TUser>(IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.SendEmailConfirmationCodeAsync(guid, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleConfirmEmail<TUser>(ConfirmEmailRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var guid)) return Results.Unauthorized();

        var result = await authService.ConfirmEmailAsync(guid, request.Code, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleResetPassword<TUser>(ResetPasswordRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.ResetPasswordAsync(request, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleVerifyResetCode<TUser>(VerifyResetCodeRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.VerifyResetCodeAsync(request, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static RequestMetadata GetMetadata(HttpContext context) =>
        new(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"].ToString());

    // Tokens and emails go after '#': browsers do not send that part, so it stays out of server logs.
    private static IResult OAuthRedirect(string? returnUrl, string error, AuthPackageOptions opt, string query = "", string? fragment = null)
    {
        var url = GetFinalRedirectUrl(returnUrl, opt);
        var hash = url.IndexOf('#');
        var oldFragment = hash < 0 ? "" : url[hash..];
        if (hash >= 0) url = url[..hash];
        return Results.Redirect($"{url}{(url.Contains('?') ? "&" : "?")}error={error}{query}{(fragment == null ? oldFragment : "#" + fragment)}");
    }

    internal static string GetFinalRedirectUrl(string? returnUrl, AuthPackageOptions opt)
    {
        var baseUrl = string.IsNullOrWhiteSpace(opt.FrontendUrl) ? "/" : opt.FrontendUrl.TrimEnd('/');

        // Browsers remove tabs and line breaks, which would turn "/<tab>/host" into "//host".
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Any(char.IsControl)) return baseUrl;

        // Before the absolute check, because on Linux .NET reads "/path" as an absolute file path.
        // Browsers read "//host" and "/\\host" as another site.
        if (returnUrl[0] == '/' && !returnUrl.StartsWith("//", StringComparison.Ordinal) && !returnUrl.StartsWith("/\\", StringComparison.Ordinal))
            return baseUrl == "/" ? returnUrl : $"{baseUrl}{returnUrl}";

        if (Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri))
        {
            if (!string.IsNullOrEmpty(opt.FrontendUrl))
            {
                var frontendUri = new Uri(opt.FrontendUrl);
                if (uri.Host.Equals(frontendUri.Host, StringComparison.OrdinalIgnoreCase))
                {
                    return returnUrl;
                }
            }
            return baseUrl;
        }

        return baseUrl;
    }

    // React Native stores cookies by itself. An old one would win over the token in the body and look like a
    // stolen token, so mobile clients send this header and never get or use cookies.
    internal static bool IsMobileClient(HttpContext context) => context.Request.Headers["X-Auth-Client"] == "mobile";

    private static bool UsesCookies(HttpContext context, AuthPackageOptions options) =>
        options.Cookie.UseCookies && !IsMobileClient(context);

    // PerOrigin: each calling frontend origin gets its own refresh cookie, so two apps sharing one
    // API origin (admin + boss) never pick up each other's session. No Origin header => base name.
    private static string ResolveCookieName(HttpContext context, AuthPackageOptions options)
    {
        var name = options.Cookie.CookieName;
        if (!options.Cookie.PerOrigin) return name;
        var origin = context.Request.Headers.Origin.ToString();
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return name;
        var suffix = new string(uri.Authority.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        return $"{name}_{suffix}";
    }

    private static void AppendRefreshTokenCookie(HttpContext context, string token, AuthPackageOptions options)
    {
        var response = context.Response;
        var sameSiteMode = options.Cookie.SameSite.ToLowerInvariant() switch
        {
            "strict" => SameSiteMode.Strict,
            "lax" => SameSiteMode.Lax,
            "none" => SameSiteMode.None,
            _ => SameSiteMode.Lax
        };

        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = options.Cookie.Secure,
            SameSite = sameSiteMode,
            Expires = DateTimeOffset.UtcNow.AddDays(options.RefreshToken.ExpiryDays),
            IsEssential = true
        };

        // CHIPS — helps Safari/iOS retain cross-site refresh cookies in embedded/PWA contexts.
#if NET8_0_OR_GREATER
        if (sameSiteMode == SameSiteMode.None)
            cookieOptions.Extensions.Add("Partitioned");
#endif

        response.Cookies.Append(ResolveCookieName(context, options), token, cookieOptions);
    }

    // Delete must be issued with the same Secure/SameSite/Partitioned attributes the cookie
    // was set with — a Delete() with default (unspecified) attributes writes into a different
    // cookie jar (esp. Partitioned/CHIPS cookies in browsers) and silently fails to remove the
    // original, leaving the refresh cookie alive after "logout" on web/PC clients.
    private static void DeleteRefreshTokenCookie(HttpContext context, AuthPackageOptions options)
    {
        var response = context.Response;
        var sameSiteMode = options.Cookie.SameSite.ToLowerInvariant() switch
        {
            "strict" => SameSiteMode.Strict,
            "lax" => SameSiteMode.Lax,
            "none" => SameSiteMode.None,
            _ => SameSiteMode.Lax
        };

        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = options.Cookie.Secure,
            SameSite = sameSiteMode,
            Expires = DateTimeOffset.UnixEpoch,
        };

#if NET8_0_OR_GREATER
        if (sameSiteMode == SameSiteMode.None)
            cookieOptions.Extensions.Add("Partitioned");
#endif

        response.Cookies.Delete(ResolveCookieName(context, options), cookieOptions);
    }

    private static async Task<string?> ExtractRefreshTokenAsync(HttpContext context, AuthPackageOptions options)
    {
        if (UsesCookies(context, options) &&
            context.Request.Cookies.TryGetValue(ResolveCookieName(context, options), out var cookieToken) && !string.IsNullOrEmpty(cookieToken))
            return cookieToken;

        try
        {
            var body = await context.Request.ReadFromJsonAsync<RefreshRequest>();
            if (!string.IsNullOrWhiteSpace(body?.RefreshToken))
                return body.RefreshToken;
        }
        catch (Exception ex)
        {
            var loggerFactory = context.RequestServices.GetService<ILoggerFactory>();
            var logger = loggerFactory?.CreateLogger("Zhmdff.Auth.Endpoints");
            logger?.LogTrace(ex, "Failed to extract refresh token from request body.");
        }

        return null;
    }
}
