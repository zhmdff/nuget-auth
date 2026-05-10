using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Zhmdff.Auth;

public static class AuthExtensions
{
    public static IServiceCollection AddAuthPackage<TUser>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
    {
        services.Configure<AuthPackageOptions>(opt =>
        {
            AuthPackageOptions.BindFromEnvironment(opt, configuration);
            configureOptions?.Invoke(opt);
        });

        var rawOptions = new AuthPackageOptions();
        AuthPackageOptions.BindFromEnvironment(rawOptions, configuration);
        configureOptions?.Invoke(rawOptions);

        services.AddSingleton<EnvStartupValidator>();
        services.AddMemoryCache();

        services.AddDbContext<AuthDbContext<TUser>>(db =>
        {
            var provider = rawOptions.Database.Provider.Trim().ToLowerInvariant();
            var connStr = rawOptions.Database.ConnectionString;
            var migrationsAssembly = rawOptions.Database.MigrationsAssembly;

            if (provider == "postgres")
            {
                db.UseNpgsql(connStr, b =>
                {
                    if (!string.IsNullOrEmpty(migrationsAssembly))
                        b.MigrationsAssembly(migrationsAssembly);
                });
            }
            else
            {
                db.UseSqlServer(connStr, b =>
                {
                    if (!string.IsNullOrEmpty(migrationsAssembly))
                        b.MigrationsAssembly(migrationsAssembly);
                });
            }
        });

        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        services.TryAddScoped<IRoleRepository, RoleRepository<TUser>>();
        services.TryAddScoped<IPermissionRepository, PermissionRepository<TUser>>();

        if (rawOptions.PasswordReset.Enabled)
        {
            services.TryAddScoped<IPasswordResetOtpRepository, PasswordResetOtpRepository<TUser>>();
        }

        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        services.TryAddScoped<IPermissionResolver, DefaultPermissionResolver>();
        services.TryAddScoped<IUserClaimsEnricher, DefaultUserClaimsEnricher>();

        if (rawOptions.PasswordReset.Enabled)
        {
            if (rawOptions.PasswordReset.MailProvider.Equals("brevo", StringComparison.OrdinalIgnoreCase))
            {
                services.TryAddScoped<IMailSender, BrevoMailSender>();
            }
            else if (rawOptions.PasswordReset.MailProvider.Equals("smtp", StringComparison.OrdinalIgnoreCase))
            {
                services.TryAddScoped<IMailSender, SmtpMailSender>();
            }
            else if (rawOptions.PasswordReset.MailProvider.Equals("gmail", StringComparison.OrdinalIgnoreCase))
            {
                services.TryAddScoped<IMailSender, GmailSmtpMailSender>();
            }
            else
            {
                services.TryAddScoped<IMailSender, MailgunMailSender>();
            }
        }

        services.AddScoped<AuthService<TUser>>();
        services.TryAddScoped<IAuthService<TUser>>(sp =>
        {
            var inner = sp.GetRequiredService<AuthService<TUser>>();
            var logger = sp.GetRequiredService<IAuditLogger>();
            return new AuthServiceLoggingDecorator<TUser>(inner, logger);
        });
        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        // OAuth Providers
        if (rawOptions.OAuth.Enabled)
        {
            if (rawOptions.OAuth.Google.Enabled)
                services.AddScoped<I0AuthProvider, GoogleAuthProvider>();

            /* Missing providers - commented out to fix build
            if (rawOptions.OAuth.GitHub.Enabled)
                services.AddScoped<I0AuthProvider, GitHubAuthProvider>();

            if (rawOptions.OAuth.Facebook.Enabled)
                services.AddScoped<I0AuthProvider, FacebookAuthProvider>();

            if (rawOptions.OAuth.Apple.Enabled)
                services.AddScoped<I0AuthProvider, AppleAuthProvider>();
            */
        }

        services.AddHostedService<TokenCleanupService<TUser>>();

        if (rawOptions.SuperAdmin.CreateIfNotExists)
            services.AddHostedService<SuperAdminSeeder<TUser>>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddCookie("External", opt =>
            {
                opt.Cookie.Name = "auth_social_temp";
                opt.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddJwtBearer(opt =>
            {
                opt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = rawOptions.Jwt.Issuer,
                    ValidAudience = rawOptions.Jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(rawOptions.Jwt.SecretKey))
                };

                opt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        if (ctx.Request.Cookies.TryGetValue("auth_access", out var cookieToken))
                            ctx.Token = cookieToken;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization(opt =>
        {
            opt.AddPolicy("SuperAdminOnly", policy => policy.RequireRole(SuperAdminOptions.RoleName));
            opt.AddPolicy("AdminOrSuperAdmin", policy => policy.RequireRole("Admin", SuperAdminOptions.RoleName));
            opt.AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());
        });

        if (rawOptions.RateLimit.EnableRateLimiting)
        {
            services.AddRateLimiter(opt =>
            {
                opt.AddFixedWindowLimiter("AuthPolicy", fix =>
                {
                    fix.PermitLimit = rawOptions.RateLimit.PermitLimit;
                    fix.Window = TimeSpan.FromSeconds(rawOptions.RateLimit.WindowSeconds);
                    fix.QueueLimit = rawOptions.RateLimit.QueueLimit;
                    fix.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                });

                opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            });
        }

        if (rawOptions.PasswordReset.Enabled)
        {
            if (rawOptions.PasswordReset.MailProvider.Equals("brevo", StringComparison.OrdinalIgnoreCase))
            {
                services.AddHttpClient("Zhmdff.Auth.Brevo");
            }
            else
            {
                services.AddHttpClient("Zhmdff.Auth.Mailgun");
            }
        }

        return services;
    }

    public static WebApplication UseAuthPackage<TUser>(
        this WebApplication app,
        bool applyMigrationsOnStartup = false)
        where TUser : BaseAuthUser, new()
    {
        using (var scope = app.Services.CreateScope())
        {
            var validator = scope.ServiceProvider.GetRequiredService<EnvStartupValidator>();
            validator.Validate();

            if (applyMigrationsOnStartup)
            {
                var db = scope.ServiceProvider.GetRequiredService<AuthDbContext<TUser>>();
                try
                {
                    db.Database.Migrate();
                }
                catch (Exception ex) when (ex.Message.Contains("does not exist") || ex.Message.Contains("Invalid object name"))
                {
                    throw new InvalidOperationException(
                        "AuthPackage: Database tables are missing. Migrations need to be generated.", ex);
                }
            }
        }

        var options = app.Services.GetRequiredService<IOptions<AuthPackageOptions>>().Value;

        // CORS Middleware — uses consumer's policy, or falls back to FrontendUrl-only
        if (!string.IsNullOrEmpty(options.CorsPolicyName))
        {
            app.UseCors(options.CorsPolicyName);
        }
        else if (options.Cors.AllowAnyOrigin)
        {
            app.UseCors(b => b.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
        }
        else if (options.Cors.AllowedOrigins.Any())
        {
            app.UseCors(b => b.WithOrigins(options.Cors.AllowedOrigins.ToArray())
                .AllowAnyHeader().AllowAnyMethod().AllowCredentials());
        }
        else if (!string.IsNullOrEmpty(options.FrontendUrl))
        {
            // Fallback: allow only the frontend origin
            app.UseCors(b => b.WithOrigins(options.FrontendUrl)
                .AllowAnyHeader().AllowAnyMethod().AllowCredentials());
        }

        var secOpts = options.SecurityHeaders;
        if (secOpts.Enable)
        {
            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["X-XSS-Protection"] = "1; mode=block";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
                if (!string.IsNullOrWhiteSpace(secOpts.ContentSecurityPolicy))
                    headers["Content-Security-Policy"] = secOpts.ContentSecurityPolicy;
                await next();
            });
        }

        return app;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroup("/auth")
            .WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());

        // USE A TEMPORARY SCOPE FOR THE STARTUP OPTIONS RESOLUTION
        AuthPackageOptions options;
        using (var scope = endpoints.ServiceProvider.CreateScope())
        {
            options = scope.ServiceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;
        }

        if (options.RateLimit.EnableRateLimiting)
            group.RequireRateLimiting("AuthPolicy");

        // Auth protected group
        var authGroup = endpoints.MapGroup("/auth").RequireAuthorization();

        // Register
        group.MapPost("/register", HandleRegister<TUser>);

        // Login
        group.MapPost("/login", HandleLogin<TUser>);

        // Refresh
        group.MapPost("/refresh", HandleRefresh<TUser>);

        // Logout
        group.MapPost("/logout", HandleLogout<TUser>);

        // Change Password
        authGroup.MapPost("/change-password", HandleChangePassword<TUser>);

        // Social Providers
        MapSocialAuthEndpoints<TUser>(group, options);

        // Pass Reset
        if (options.PasswordReset.Enabled)
        {
            group.MapPost("/forgot-password", async (ForgotPasswordRequest request, IAuthService<TUser> authService, HttpContext context) =>
                Results.Ok(await authService.ForgotPasswordAsync(request, GetMetadata(context))));

            group.MapPost("/reset-password", HandleResetPassword<TUser>);
        }

        // 2FA
        authGroup.MapPost("/mfa/setup", HandleMfaSetup<TUser>);
        group.MapPost("/mfa/verify", HandleMfaVerify<TUser>);

        return endpoints;
    }

    private static void MapSocialAuthEndpoints<TUser>(RouteGroupBuilder group, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        if (!options.OAuth.Enabled) return;

        var providers = new[] { "Google", "GitHub", "Facebook", "Apple" };

        foreach (var providerName in providers)
        {
            var providerEnabled = providerName switch
            {
                "Google" => options.OAuth.Google.Enabled,
                "GitHub" => options.OAuth.GitHub.Enabled,
                "Facebook" => options.OAuth.Facebook.Enabled,
                "Apple" => options.OAuth.Apple.Enabled,
                _ => false
            };

            if (providerEnabled)
            {
                var lowerName = providerName.ToLowerInvariant();

                group.MapGet($"/{lowerName}", (string? returnUrl, HttpContext context) =>
                {
                    var p = context.RequestServices.GetServices<I0AuthProvider>().First(x => x.ProviderName == providerName);
                    return Results.Redirect(p.GetAuthorizationUrl(returnUrl ?? ""));
                });

                group.MapGet($"/{lowerName}/callback", async (string code, string? state, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt) =>
                {
                    try
                    {
                        var p = context.RequestServices.GetServices<I0AuthProvider>().First(x => x.ProviderName == providerName);
                        var socialUser = await p.ExchangeCodeAsync(code);
                        var authResult = await authService.SocialLoginAsync(socialUser.Provider, socialUser.ProviderUserId, socialUser.Email, socialUser.FullName, GetMetadata(context));

                        if (!authResult.Success) return OAuthRedirect(state, "login_failed", opt.Value);

                        if (opt.Value.Cookie.UseCookies && authResult.RefreshToken != null)
                            AppendRefreshTokenCookie(context.Response, authResult.RefreshToken, opt.Value);

                        return Results.Redirect(GetFinalRedirectUrl(state, opt.Value));
                    }
                    catch (Exception)
                    {
                        return OAuthRedirect(state, "social_auth_error", opt.Value);
                    }
                });
            }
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

    private static async Task<IResult> HandleMfaVerify<TUser>(MfaVerifyRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.VerifyTwoFactorAsync(request.UserId, request.Code, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
            AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleRegister<TUser>(RegisterRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.RegisterAsync(request, GetMetadata(context), context.User);
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static async Task<IResult> HandleLogin<TUser>(LoginRequest request, IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.LoginAsync(request, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
            AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleRefresh<TUser>(IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        string? refreshToken = null;
        if (opt.Value.Cookie.UseCookies)
            context.Request.Cookies.TryGetValue(opt.Value.Cookie.CookieName, out refreshToken);

        if (string.IsNullOrEmpty(refreshToken))
        {
            try { var body = await context.Request.ReadFromJsonAsync<RefreshRequest>(); refreshToken = body?.RefreshToken; } catch { }
        }

        if (string.IsNullOrEmpty(refreshToken)) return Results.BadRequest(new { error = "Refresh token missing" });

        var result = await authService.RefreshTokenAsync(refreshToken, GetMetadata(context));
        if (!result.Success) return Results.BadRequest(result);

        if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
            AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

        return Results.Ok(result);
    }

    private static async Task<IResult> HandleLogout<TUser>(IAuthService<TUser> authService, HttpContext context, IOptions<AuthPackageOptions> opt)
        where TUser : BaseAuthUser, new()
    {
        string? refreshToken = null;
        if (opt.Value.Cookie.UseCookies)
        {
            context.Request.Cookies.TryGetValue(opt.Value.Cookie.CookieName, out refreshToken);
            context.Response.Cookies.Delete(opt.Value.Cookie.CookieName);
        }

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

    private static async Task<IResult> HandleResetPassword<TUser>(ResetPasswordRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.ResetPasswordAsync(request, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static RequestMetadata GetMetadata(HttpContext context) =>
        new(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"].ToString());

    private static IResult OAuthRedirect(string? returnUrl, string error, AuthPackageOptions opt)
    {
        var url = GetFinalRedirectUrl(returnUrl, opt);
        return Results.Redirect($"{url}{(url.Contains('?') ? "&" : "?")}error={error}");
    }

    private static string GetFinalRedirectUrl(string? returnUrl, AuthPackageOptions opt)
    {
        var baseUrl = string.IsNullOrWhiteSpace(opt.FrontendUrl) ? "/" : opt.FrontendUrl.TrimEnd('/');

        if (string.IsNullOrEmpty(returnUrl)) return baseUrl;

        // Secure Redirect: If returnUrl is absolute, validate it against FrontendUrl host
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

        // Handle relative paths
        if (returnUrl.StartsWith('/'))
        {
            return baseUrl == "/" ? returnUrl : $"{baseUrl}{returnUrl}";
        }

        return baseUrl;
    }

    private static void AppendRefreshTokenCookie(HttpResponse response, string token, AuthPackageOptions options)
    {
        var sameSiteMode = options.Cookie.SameSite.ToLowerInvariant() switch
        {
            "strict" => SameSiteMode.Strict,
            "lax" => SameSiteMode.Lax,
            "none" => SameSiteMode.None,
            _ => SameSiteMode.Strict
        };

        response.Cookies.Append(options.Cookie.CookieName, token, new CookieOptions
        {
            HttpOnly = options.Cookie.HttpOnly,
            Secure = sameSiteMode == SameSiteMode.None || options.Cookie.Secure, // Must be Secure if SameSite=None
            SameSite = sameSiteMode,
            Expires = DateTimeOffset.UtcNow.AddDays(options.RefreshToken.ExpiryDays),
            IsEssential = true
        });
    }
}
