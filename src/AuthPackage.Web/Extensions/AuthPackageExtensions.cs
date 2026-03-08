using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Core.Utilities;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Infrastructure.Repositories;
using AuthPackage.Infrastructure.Services;
using AuthPackage.Infrastructure.Strategies;
using AuthPackage.Seeder;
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

namespace AuthPackage.Web.Extensions;

public static class AuthPackageExtensions
{
    /// <summary>
    /// Registers all AuthPackage services. Configuration is read from environment variables first,
    /// then merged with code-based configuration in the provided action.
    /// </summary>
    public static IServiceCollection AddAuthPackage<TUser>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
    {
        // Bind from ENV
        services.Configure<AuthPackageOptions>(opt =>
        {
            BindFromEnvironment(opt, configuration);
            configureOptions?.Invoke(opt);
        });

        var rawOptions = new AuthPackageOptions();
        BindFromEnvironment(rawOptions, configuration);
        configureOptions?.Invoke(rawOptions);

        // Validate ENV on startup
        services.AddSingleton<EnvStartupValidator>();

        // EF Core with provider abstraction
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

        // Repositories
        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        services.TryAddScoped<IRoleRepository, RoleRepository<TUser>>();
        services.TryAddScoped<IPermissionRepository, PermissionRepository<TUser>>();
        services.TryAddScoped<IPasswordResetOtpRepository, PasswordResetOtpRepository<TUser>>();

        // Strategies — all replaceable via TryAdd
        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        services.TryAddScoped<IPermissionResolver, DefaultPermissionResolver>();
        services.TryAddScoped<IUserClaimsEnricher, DefaultUserClaimsEnricher>();
        services.TryAddScoped<IMailSender, MailgunMailSender>();

        // Services
        services.TryAddScoped<IAuthService<TUser>, AuthService<TUser>>();
        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        // Background Services
        services.AddHostedService<TokenCleanupService<TUser>>();

        // SuperAdmin Seeder
        if (rawOptions.SuperAdmin.CreateIfNotExists)
            services.AddHostedService<SuperAdminSeeder<TUser>>();

        // Authentication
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

                // Extract refresh token from cookie for WebSocket/SignalR support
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

        // Authorization policies
        services.AddAuthorization(opt =>
        {
            opt.AddPolicy("SuperAdminOnly", policy => policy.RequireRole(SuperAdminOptions.RoleName));
            opt.AddPolicy("AdminOrSuperAdmin", policy => policy.RequireRole("Admin", SuperAdminOptions.RoleName));
            opt.AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());
        });

        // Rate Limiting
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

        // CORS recommendation: add services.AddCors() in host app with restricted origins
        // CSRF recommendation: use Antiforgery or SameSite=Strict cookies (configured below)

        // Mailgun Client
        services.AddHttpClient("AuthPackage.Mailgun");

        return services;
    }

    /// <summary>
    /// Runs ENV startup validation, applies DB migrations, and configures middleware.
    /// Call after app.UseRouting().
    /// </summary>
    public static WebApplication UseAuthPackage<TUser>(
        this WebApplication app,
        bool applyMigrationsOnStartup = false)
        where TUser : BaseAuthUser, new()
    {
        // Fail-fast ENV validation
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
                        "AuthPackage: Database tables are missing. This usually means you haven't generated your project's migrations yet. " +
                        "Run: 'dotnet ef migrations add InitialCreate --output-dir Migrations' then try again.", ex);
                }
            }
        }

        // Security headers middleware
        var secOpts = app.Services.GetRequiredService<IOptions<AuthPackageOptions>>().Value.SecurityHeaders;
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

    /// <summary>
    /// Maps /auth/* endpoints (register, login, refresh, logout, change-password).
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroup("/auth")
            .WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());

        var optionsProvider = endpoints.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthPackageOptions>>();

        var options = optionsProvider.Value;

        if (options.RateLimit.EnableRateLimiting)
            group.RequireRateLimiting("AuthPolicy");

        // POST /auth/register
        group.MapPost("/register", async (
            RegisterRequest request,
            IAuthService<TUser> authService,
            HttpContext context) =>
        {
            var validationErrors = InputValidator.Validate(request);
            if (validationErrors != null)
                return Results.ValidationProblem(validationErrors);

            var meta = GetMetadata(context);
            var result = await authService.RegisterAsync(request, meta);

            if (result.Success)
                return Results.Ok(result);

            return Results.BadRequest(result);
        });

        // POST /auth/login
        group.MapPost("/login", async (
            LoginRequest request,
            IAuthService<TUser> authService,
            HttpContext context,
            Microsoft.Extensions.Options.IOptions<AuthPackageOptions> opt) =>
        {
            var validationErrors = InputValidator.Validate(request);
            if (validationErrors != null)
                return Results.ValidationProblem(validationErrors);

            var meta = GetMetadata(context);
            var result = await authService.LoginAsync(request, meta);

            if (!result.Success)
                return Results.BadRequest(result);

            if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

            return Results.Ok(result);
        });

        // POST /auth/refresh
        group.MapPost("/refresh", async (
            IAuthService<TUser> authService,
            HttpContext context,
            Microsoft.Extensions.Options.IOptions<AuthPackageOptions> opt) =>
        {
            string? refreshToken = null;

            if (opt.Value.Cookie.UseCookies)
                context.Request.Cookies.TryGetValue(opt.Value.Cookie.CookieName, out refreshToken);

            if (string.IsNullOrEmpty(refreshToken))
            {
                try
                {
                    var body = await context.Request.ReadFromJsonAsync<RefreshRequest>();
                    refreshToken = body?.RefreshToken;
                }
                catch { }
            }

            if (string.IsNullOrEmpty(refreshToken))
                return Results.BadRequest(new { error = "Refresh token missing" });

            var meta = GetMetadata(context);
            var result = await authService.RefreshTokenAsync(refreshToken, meta);

            if (!result.Success)
                return Results.BadRequest(result);

            if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

            return Results.Ok(result);
        });

        // POST /auth/logout
        group.MapPost("/logout", async (
            IAuthService<TUser> authService,
            HttpContext context,
            Microsoft.Extensions.Options.IOptions<AuthPackageOptions> opt) =>
        {
            string? refreshToken = null;

            if (opt.Value.Cookie.UseCookies)
            {
                context.Request.Cookies.TryGetValue(opt.Value.Cookie.CookieName, out refreshToken);
                context.Response.Cookies.Delete(opt.Value.Cookie.CookieName);
            }

            if (!string.IsNullOrEmpty(refreshToken))
                await authService.LogoutAsync(refreshToken);

            return Results.Ok();
        });

        // Authenticated auth endpoints (separate group to avoid AllowAnonymous override)
        var authGroup = endpoints.MapGroup("/auth")
            .RequireAuthorization();

        // POST /auth/change-password  (requires auth)
        authGroup.MapPost("/change-password", async (
            ChangePasswordRequest request,
            IAuthService<TUser> authService,
            HttpContext context) =>
        {
            var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var meta = GetMetadata(context);
            var result = await authService.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, meta);

            return result.Success ? Results.Ok() : Results.BadRequest(new { error = result.ErrorMessage });
        });

        // Google Authentication endpoints
        if (options.Google.Enabled)
        {
            // GET /auth/google
            group.MapGet("/google", (string? returnUrl) =>
            {
                var props = new AuthenticationProperties
                {
                    RedirectUri = "/auth/google-callback" + (!string.IsNullOrEmpty(returnUrl) ? "?returnUrl=" + returnUrl : "")
                };
                return Results.Challenge(props, new[] { "Google" });
            });

            // GET /auth/google-callback
            group.MapGet("/google-callback", async (
                HttpContext context,
                IAuthService<TUser> authService,
                IOptions<AuthPackageOptions> opt,
                string? returnUrl) =>
            {
                var result = await context.AuthenticateAsync("External");
                if (!result.Succeeded)
                {
                    var failUrl = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
                    return Results.Redirect($"{failUrl}{(failUrl.Contains('?') ? "&" : "?")}error=google_auth_failed");
                }

                var email = result.Principal?.FindFirstValue(ClaimTypes.Email);
                var sub   = result.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var name  = result.Principal?.FindFirstValue(ClaimTypes.Name);

                if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(sub))
                {
                    var failUrl = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
                    return Results.Redirect($"{failUrl}{(failUrl.Contains('?') ? "&" : "?")}error=missing_claims");
                }

                // Clear temp cookie
                await context.SignOutAsync("External");

                var meta = GetMetadata(context);
                var authResult = await authService.SocialLoginAsync("Google", sub, email, name, meta);

                if (!authResult.Success)
                {
                    var failUrl = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
                    return Results.Redirect($"{failUrl}{(failUrl.Contains('?') ? "&" : "?")}error=login_failed");
                }

                if (opt.Value.Cookie.UseCookies && authResult.RefreshToken != null)
                    AppendRefreshTokenCookie(context.Response, authResult.RefreshToken, opt.Value);

                // Always redirect in the browser flow
                var finalUrl = returnUrl;
                if (string.IsNullOrEmpty(finalUrl))
                {
                    finalUrl = string.IsNullOrEmpty(opt.Value.FrontendUrl) ? "/" : opt.Value.FrontendUrl;
                }
                else
                {
                    // If it's a relative path, prefix it with FrontendUrl if available
                    if (IsLocalUrl(finalUrl) && !string.IsNullOrEmpty(opt.Value.FrontendUrl))
                    {
                        var baseUrl = opt.Value.FrontendUrl.TrimEnd('/');
                        finalUrl = $"{baseUrl}{finalUrl}";
                    }
                    
                    // Relaxed validation: Allow relative OR absolute URLs to support frontend redirection
                    if (!IsLocalUrl(finalUrl) && !Uri.TryCreate(finalUrl, UriKind.Absolute, out _))
                    {
                        finalUrl = string.IsNullOrEmpty(opt.Value.FrontendUrl) ? "/" : opt.Value.FrontendUrl;
                    }
                }

                return Results.Redirect(finalUrl);
            });
        }

        // POST /auth/forgot-password
        group.MapPost("/forgot-password", async (
            ForgotPasswordRequest request,
            IAuthService<TUser> authService,
            HttpContext context) =>
        {
            var validationErrors = InputValidator.Validate(request);
            if (validationErrors != null)
                return Results.ValidationProblem(validationErrors);

            var meta = GetMetadata(context);
            var result = await authService.ForgotPasswordAsync(request, meta);
            return Results.Ok(result);
        });

        // POST /auth/reset-password
        group.MapPost("/reset-password", async (
            ResetPasswordRequest request,
            IAuthService<TUser> authService,
            HttpContext context) =>
        {
            var validationErrors = InputValidator.Validate(request);
            if (validationErrors != null)
                return Results.ValidationProblem(validationErrors);

            var meta = GetMetadata(context);
            var result = await authService.ResetPasswordAsync(request, meta);

            if (result.Success)
                return Results.Ok(result);

            return Results.BadRequest(result);
        });

        return endpoints;
    }

    // ---- Helpers ----

    private static RequestMetadata GetMetadata(HttpContext context) =>
        new(
            context.Connection.RemoteIpAddress?.ToString(),
            context.Request.Headers["User-Agent"].ToString());

    /// <summary>
    /// Returns true only for relative URLs that start with '/' and do not
    /// contain '//' (which would allow scheme-relative external redirects).
    /// </summary>
    private static bool IsLocalUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return false;
        return url.StartsWith('/') && !url.StartsWith("//");
    }

    private static void AppendRefreshTokenCookie(HttpResponse response, string token, AuthPackageOptions options)
    {
        var cookieOptions = new Microsoft.AspNetCore.Http.CookieOptions
        {
            HttpOnly = options.Cookie.HttpOnly,
            Secure = options.Cookie.Secure,
            SameSite = options.Cookie.SameSite.ToLowerInvariant() switch
            {
                "strict" => SameSiteMode.Strict,
                "lax" => SameSiteMode.Lax,
                "none" => SameSiteMode.None,
                _ => SameSiteMode.Strict
            },
            Expires = DateTimeOffset.UtcNow.AddDays(options.RefreshToken.ExpiryDays),
            IsEssential = true
        };
        response.Cookies.Append(options.Cookie.CookieName, token, cookieOptions);
    }

    /// <summary>
    /// Binds AuthPackageOptions from environment variables.
    /// ENV variables take priority over code-configured values.
    /// </summary>
    internal static void BindFromEnvironment(AuthPackageOptions opt, IConfiguration config)
    {
        // JWT
        var jwtSecret = config["AUTH_JWT_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_SECRET");
        if (!string.IsNullOrEmpty(jwtSecret)) opt.Jwt.SecretKey = jwtSecret;

        var jwtIssuer = config["AUTH_JWT_ISSUER"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_ISSUER");
        if (!string.IsNullOrEmpty(jwtIssuer)) opt.Jwt.Issuer = jwtIssuer;

        var jwtAudience = config["AUTH_JWT_AUDIENCE"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_AUDIENCE");
        if (!string.IsNullOrEmpty(jwtAudience)) opt.Jwt.Audience = jwtAudience;

        if (int.TryParse(
            config["AUTH_JWT_EXP_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_EXP_MINUTES"),
            out var jwtExp)) opt.Jwt.ExpiryMinutes = jwtExp;

        // Refresh Token
        if (int.TryParse(
            config["AUTH_REFRESH_TOKEN_EXP_DAYS"] ?? Environment.GetEnvironmentVariable("AUTH_REFRESH_TOKEN_EXP_DAYS"),
            out var rtDays)) opt.RefreshToken.ExpiryDays = rtDays;

        // Database
        var dbProvider = config["AUTH_DB_PROVIDER"] ?? Environment.GetEnvironmentVariable("AUTH_DB_PROVIDER");
        if (!string.IsNullOrEmpty(dbProvider)) opt.Database.Provider = dbProvider;

        var dbConnStr = config["AUTH_DB_CONNECTION_STRING"] ?? Environment.GetEnvironmentVariable("AUTH_DB_CONNECTION_STRING");
        if (!string.IsNullOrEmpty(dbConnStr)) opt.Database.ConnectionString = dbConnStr;

        var dbMigAsm = config["AUTH_DB_MIGRATIONS_ASSEMBLY"] ?? Environment.GetEnvironmentVariable("AUTH_DB_MIGRATIONS_ASSEMBLY");
        if (!string.IsNullOrEmpty(dbMigAsm)) opt.Database.MigrationsAssembly = dbMigAsm;

        // SuperAdmin
        var saUser = config["AUTH_SUPERADMIN_USERNAME"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_USERNAME");
        if (!string.IsNullOrEmpty(saUser)) opt.SuperAdmin.Username = saUser;

        var saEmail = config["AUTH_SUPERADMIN_EMAIL"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_EMAIL");
        if (!string.IsNullOrEmpty(saEmail)) opt.SuperAdmin.Email = saEmail;

        var saPhone = config["AUTH_SUPERADMIN_PHONE"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_PHONE");
        if (!string.IsNullOrEmpty(saPhone)) opt.SuperAdmin.Phone = saPhone;

        var saPass = config["AUTH_SUPERADMIN_PASSWORD"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_PASSWORD");
        if (!string.IsNullOrEmpty(saPass)) opt.SuperAdmin.Password = saPass;

        var saCreate = config["AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS");
        if (!string.IsNullOrEmpty(saCreate) && bool.TryParse(saCreate, out var createSa)) 
            opt.SuperAdmin.CreateIfNotExists = createSa;

        // ENV Secret
        var envSecret = config["AUTH_ENV_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_ENV_SECRET");
        if (!string.IsNullOrEmpty(envSecret)) opt.EnvSecret = envSecret;

        // Project ID
        var projectId = config["AUTH_PROJECT_ID"] ?? Environment.GetEnvironmentVariable("AUTH_PROJECT_ID");
        if (!string.IsNullOrEmpty(projectId)) opt.ProjectId = projectId;

        // Emergency Access
        var emergEnabled = config["AUTH_EMERGENCY_ACCESS_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_ENABLED");
        if (!string.IsNullOrEmpty(emergEnabled) && bool.TryParse(emergEnabled, out var eEnabled)) 
            opt.EmergencyAccess.Enabled = eEnabled;

        var emergKey = config["AUTH_EMERGENCY_ACCESS_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_KEY");
        if (!string.IsNullOrEmpty(emergKey)) opt.EmergencyAccess.Key = emergKey;

        // Password Policy
        if (int.TryParse(
            config["AUTH_PASSWORD_MIN_LENGTH"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_MIN_LENGTH"),
            out var minLen)) opt.Password.MinLength = minLen;

        var reqUpper = config["AUTH_PASSWORD_REQUIRE_UPPERCASE"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_UPPERCASE");
        if (!string.IsNullOrEmpty(reqUpper) && bool.TryParse(reqUpper, out var upper)) 
            opt.Password.RequireUppercase = upper;
            
        var reqLower = config["AUTH_PASSWORD_REQUIRE_LOWERCASE"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_LOWERCASE");
        if (!string.IsNullOrEmpty(reqLower) && bool.TryParse(reqLower, out var lower)) 
            opt.Password.RequireLowercase = lower;
            
        var reqDigit = config["AUTH_PASSWORD_REQUIRE_DIGIT"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_DIGIT");
        if (!string.IsNullOrEmpty(reqDigit) && bool.TryParse(reqDigit, out var digit)) 
            opt.Password.RequireDigit = digit;
            
        var reqSpecial = config["AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR");
        if (!string.IsNullOrEmpty(reqSpecial) && bool.TryParse(reqSpecial, out var special)) 
            opt.Password.RequireSpecialChar = special;

        var bcryptWork = config["AUTH_BCRYPT_WORK_FACTOR"] ?? Environment.GetEnvironmentVariable("AUTH_BCRYPT_WORK_FACTOR");
        if (!string.IsNullOrEmpty(bcryptWork) && int.TryParse(bcryptWork, out var work))
            opt.Password.BcryptWorkFactor = work;

        // Google OAuth
        var googleEnabled = config["AUTH_GOOGLE_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_ENABLED");
        if (!string.IsNullOrEmpty(googleEnabled) && bool.TryParse(googleEnabled, out var gEnabled)) 
            opt.Google.Enabled = gEnabled;

        var gClientId = config["AUTH_GOOGLE_CLIENT_ID"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_CLIENT_ID");
        if (!string.IsNullOrEmpty(gClientId)) opt.Google.ClientId = gClientId;

        var gClientSecret = config["AUTH_GOOGLE_CLIENT_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_CLIENT_SECRET");
        if (!string.IsNullOrEmpty(gClientSecret)) opt.Google.ClientSecret = gClientSecret;

        // Role Options
        var allowMultipleRoles = config["AUTH_ROLE_ALLOW_MULTIPLE"] ?? Environment.GetEnvironmentVariable("AUTH_ROLE_ALLOW_MULTIPLE");
        if (!string.IsNullOrEmpty(allowMultipleRoles) && bool.TryParse(allowMultipleRoles, out var allowMultiple))
            opt.Role.AllowMultipleRoles = allowMultiple;

        // Lockout Options (Gap C)
        if (int.TryParse(
            config["AUTH_LOCKOUT_MAX_ATTEMPTS"] ?? Environment.GetEnvironmentVariable("AUTH_LOCKOUT_MAX_ATTEMPTS"),
            out var maxAttempts)) opt.Lockout.MaxFailedAttempts = maxAttempts;

        if (int.TryParse(
            config["AUTH_LOCKOUT_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_LOCKOUT_MINUTES"),
            out var lockoutMins)) opt.Lockout.LockoutMinutes = lockoutMins;

        // Rate Limit Options (Gap C)
        var rlEnabled = config["AUTH_RATELIMIT_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_ENABLED");
        if (!string.IsNullOrEmpty(rlEnabled) && bool.TryParse(rlEnabled, out var rlEnabledVal))
            opt.RateLimit.EnableRateLimiting = rlEnabledVal;

        if (int.TryParse(
            config["AUTH_RATELIMIT_PERMIT_LIMIT"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_PERMIT_LIMIT"),
            out var permitLimit)) opt.RateLimit.PermitLimit = permitLimit;

        if (int.TryParse(
            config["AUTH_RATELIMIT_WINDOW_SECONDS"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_WINDOW_SECONDS"),
            out var windowSecs)) opt.RateLimit.WindowSeconds = windowSecs;

        if (int.TryParse(
            config["AUTH_RATELIMIT_QUEUE_LIMIT"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_QUEUE_LIMIT"),
            out var queueLim)) opt.RateLimit.QueueLimit = queueLim;

        // Security Headers Options (Gap B)
        var shEnabled = config["AUTH_SECURITY_HEADERS_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_SECURITY_HEADERS_ENABLED");
        if (!string.IsNullOrEmpty(shEnabled) && bool.TryParse(shEnabled, out var shEnabledVal))
            opt.SecurityHeaders.Enable = shEnabledVal;

        var csp = config["AUTH_SECURITY_HEADERS_CSP"] ?? Environment.GetEnvironmentVariable("AUTH_SECURITY_HEADERS_CSP");
        if (!string.IsNullOrEmpty(csp)) opt.SecurityHeaders.ContentSecurityPolicy = csp;

        // Frontend URL
        var fUrl = config["AUTH_FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("AUTH_FRONTEND_URL");
        if (!string.IsNullOrEmpty(fUrl)) opt.FrontendUrl = fUrl;

        // Password Reset / Mailgun
        if (int.TryParse(
            config["AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES"),
            out var otpExp)) opt.PasswordReset.OtpExpiryMinutes = otpExp;

        var mgDomain = config["AUTH_MAILGUN_DOMAIN"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_DOMAIN");
        if (!string.IsNullOrEmpty(mgDomain)) opt.PasswordReset.MailgunDomain = mgDomain;

        var mgKey = config["AUTH_MAILGUN_API_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_API_KEY");
        if (!string.IsNullOrEmpty(mgKey)) opt.PasswordReset.MailgunApiKey = mgKey;

        var mgFrom = config["AUTH_MAILGUN_FROM"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_FROM");
        if (!string.IsNullOrEmpty(mgFrom)) opt.PasswordReset.FromAddress = mgFrom;
    }
}

// Request records
public record RefreshRequest(string RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
