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
            else
            {
                services.TryAddScoped<IMailSender, MailgunMailSender>();
            }
        }

        services.TryAddScoped<IAuthService<TUser>, AuthService<TUser>>();
        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        services.AddHostedService<TokenCleanupService<TUser>>();

        if (rawOptions.SuperAdmin.CreateIfNotExists)
            services.AddHostedService<SuperAdminSeeder<TUser>>();

        var authBuilder = services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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

        if (rawOptions.Google.Enabled)
        {
            authBuilder.AddGoogle(opt =>
            {
                opt.ClientId = rawOptions.Google.ClientId;
                opt.ClientSecret = rawOptions.Google.ClientSecret;
                opt.SignInScheme = "External";
                opt.CallbackPath = "/signin-google";
            });
        }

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

        // 7. CORS
        if (rawOptions.Cors.AllowAnyOrigin || rawOptions.Cors.AllowedOrigins.Any())
        {
            services.AddCors(opt =>
            {
                opt.AddPolicy("ZhmdffAuthCors", builder =>
                {
                    if (rawOptions.Cors.AllowAnyOrigin)
                    {
                        builder.AllowAnyOrigin()
                               .AllowAnyHeader()
                               .AllowAnyMethod();
                    }
                    else
                    {
                        builder.WithOrigins(rawOptions.Cors.AllowedOrigins.ToArray())
                               .AllowAnyHeader()
                               .AllowAnyMethod()
                               .AllowCredentials();
                    }
                });
            });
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

        // CORS Middleware
        if (options.Cors.AllowAnyOrigin || options.Cors.AllowedOrigins.Any())
        {
            app.UseCors("ZhmdffAuthCors");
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

        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<AuthPackageOptions>>().Value;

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

        // Google flow
        if (options.Google.Enabled)
        {
            group.MapGet("/google", (string? returnUrl) => 
                Results.Challenge(new AuthenticationProperties { RedirectUri = "/auth/google-callback" + (returnUrl != null ? "?returnUrl=" + returnUrl : "") }, new[] { "Google" }));

            group.MapGet("/google-callback", HandleGoogleCallback<TUser>);
        }

        // Pass Reset
        if (options.PasswordReset.Enabled)
        {
            group.MapPost("/forgot-password", async (ForgotPasswordRequest request, IAuthService<TUser> authService, HttpContext context) =>
                Results.Ok(await authService.ForgotPasswordAsync(request, GetMetadata(context))));

            group.MapPost("/reset-password", HandleResetPassword<TUser>);
        }

        return endpoints;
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

    private static async Task<IResult> HandleGoogleCallback<TUser>(HttpContext context, IAuthService<TUser> authService, IOptions<AuthPackageOptions> opt, string? returnUrl)
        where TUser : BaseAuthUser, new()
    {
        var result = await context.AuthenticateAsync("External");
        if (!result.Succeeded) return GoogleRedirect(returnUrl, "google_auth_failed", opt.Value);

        var email = result.Principal?.FindFirstValue(ClaimTypes.Email);
        var sub   = result.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var name  = result.Principal?.FindFirstValue(ClaimTypes.Name);

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(sub)) return GoogleRedirect(returnUrl, "missing_claims", opt.Value);

        await context.SignOutAsync("External");
        var authResult = await authService.SocialLoginAsync("Google", sub, email, name, GetMetadata(context));

        if (!authResult.Success) return GoogleRedirect(returnUrl, "login_failed", opt.Value);

        if (opt.Value.Cookie.UseCookies && authResult.RefreshToken != null)
            AppendRefreshTokenCookie(context.Response, authResult.RefreshToken, opt.Value);

        return Results.Redirect(GetFinalRedirectUrl(returnUrl, opt.Value));
    }

    private static async Task<IResult> HandleResetPassword<TUser>(ResetPasswordRequest request, IAuthService<TUser> authService, HttpContext context)
        where TUser : BaseAuthUser, new()
    {
        var result = await authService.ResetPasswordAsync(request, GetMetadata(context));
        return result.Success ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static RequestMetadata GetMetadata(HttpContext context) =>
        new(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"].ToString());

    private static IResult GoogleRedirect(string? returnUrl, string error, AuthPackageOptions opt)
    {
        var url = GetFinalRedirectUrl(returnUrl, opt);
        return Results.Redirect($"{url}{(url.Contains('?') ? "&" : "?")}error={error}");
    }

    private static string GetFinalRedirectUrl(string? returnUrl, AuthPackageOptions opt)
    {
        if (string.IsNullOrEmpty(returnUrl)) return string.IsNullOrEmpty(opt.FrontendUrl) ? "/" : opt.FrontendUrl;
        if (returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !string.IsNullOrEmpty(opt.FrontendUrl))
            return $"{opt.FrontendUrl.TrimEnd('/')}{returnUrl}";
        return returnUrl;
    }

    private static void AppendRefreshTokenCookie(HttpResponse response, string token, AuthPackageOptions options)
    {
        response.Cookies.Append(options.Cookie.CookieName, token, new CookieOptions
        {
            HttpOnly = options.Cookie.HttpOnly,
            Secure = options.Cookie.Secure,
            SameSite = options.Cookie.SameSite.ToLowerInvariant() switch { "strict" => SameSiteMode.Strict, "lax" => SameSiteMode.Lax, "none" => SameSiteMode.None, _ => SameSiteMode.Strict },
            Expires = DateTimeOffset.UtcNow.AddDays(options.RefreshToken.ExpiryDays),
            IsEssential = true
        });
    }
}
