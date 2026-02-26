using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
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
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
using System.Security.Claims;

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

            if (provider == "postgres")
                db.UseNpgsql(connStr);
            else
                db.UseSqlServer(connStr);
        });

        // Repositories
        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        services.TryAddScoped<IRoleRepository, RoleRepository<TUser>>();
        services.TryAddScoped<IPermissionRepository, PermissionRepository<TUser>>();

        // Strategies — all replaceable via TryAdd
        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        services.TryAddScoped<IPermissionResolver, DefaultPermissionResolver>();
        services.TryAddScoped<IUserClaimsEnricher, DefaultUserClaimsEnricher>();

        // Services
        services.TryAddScoped<IAuthService<TUser>, AuthService<TUser>>();
        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        // Background Services
        services.AddHostedService<TokenCleanupService<TUser>>();

        // SuperAdmin Seeder
        if (rawOptions.SuperAdmin.CreateIfNotExists)
            services.AddHostedService<SuperAdminSeeder<TUser>>();

        // JWT Authentication
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
                db.Database.Migrate();
            }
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
            var meta = GetMetadata(context);
            var result = await authService.RegisterAsync(request, meta);

            if (result.Success)
                return Results.Ok(new { result.User });

            return Results.BadRequest(new { error = result.ErrorMessage });
        });

        // POST /auth/login
        group.MapPost("/login", async (
            LoginRequest request,
            IAuthService<TUser> authService,
            HttpContext context,
            Microsoft.Extensions.Options.IOptions<AuthPackageOptions> opt) =>
        {
            var meta = GetMetadata(context);
            var result = await authService.LoginAsync(request, meta);

            if (!result.Success)
                return Results.BadRequest(new { error = result.ErrorMessage });

            if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

            return Results.Ok(new
            {
                result.AccessToken,
                result.RefreshToken,
                result.User,
                result.Roles,
                result.Permissions
            });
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
                return Results.BadRequest(new { error = result.ErrorMessage });

            if (opt.Value.Cookie.UseCookies && result.RefreshToken != null)
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, opt.Value);

            return Results.Ok(new
            {
                result.AccessToken,
                result.RefreshToken,
                result.User,
                result.Roles,
                result.Permissions
            });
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

        // POST /auth/change-password  (requires auth)
        endpoints.MapPost("/auth/change-password", async (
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
        }).RequireAuthorization();

        return endpoints;
    }

    // ---- Helpers ----

    private static RequestMetadata GetMetadata(HttpContext context) =>
        new(
            context.Connection.RemoteIpAddress?.ToString(),
            context.Request.Headers["User-Agent"].ToString());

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
        if (bool.TryParse(saCreate, out var createSa)) opt.SuperAdmin.CreateIfNotExists = createSa;

        // ENV Secret
        var envSecret = config["AUTH_ENV_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_ENV_SECRET");
        if (!string.IsNullOrEmpty(envSecret)) opt.EnvSecret = envSecret;

        // Project ID
        var projectId = config["AUTH_PROJECT_ID"] ?? Environment.GetEnvironmentVariable("AUTH_PROJECT_ID");
        if (!string.IsNullOrEmpty(projectId)) opt.ProjectId = projectId;

        // Emergency Access
        var emergEnabled = config["AUTH_EMERGENCY_ACCESS_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_ENABLED");
        if (bool.TryParse(emergEnabled, out var eEnabled)) opt.EmergencyAccess.Enabled = eEnabled;

        var emergKey = config["AUTH_EMERGENCY_ACCESS_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_KEY");
        if (!string.IsNullOrEmpty(emergKey)) opt.EmergencyAccess.Key = emergKey;
    }
}

// Request records
public record RefreshRequest(string RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
