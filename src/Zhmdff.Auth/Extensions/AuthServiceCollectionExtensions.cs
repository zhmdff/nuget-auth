using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#if NET7_0_OR_GREATER
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
#endif
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json.Serialization;

namespace Zhmdff.Auth;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddAuthPackageInternal<TUser>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
    {
        return services.AddAuthPackageInternal<TUser, AuthDbContext<TUser>>(configuration, configureOptions);
    }

    public static IServiceCollection AddAuthPackageInternal<TUser, TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
        where TContext : AuthDbContext<TUser>
    {
        var options = new AuthPackageOptions();
        AuthPackageOptions.BindFromEnvironment(options, configuration);
        configureOptions?.Invoke(options);

        services.Configure<AuthPackageOptions>(opt =>
        {
            AuthPackageOptions.BindFromEnvironment(opt, configuration);
            configureOptions?.Invoke(opt);
        });

        // Register sub-options for specific injection
        services.AddSingleton(options.SecurityHeaders);
        services.AddSingleton(options.Cors);
        services.AddSingleton(options.RateLimit);

        services.AddSingleton<EnvStartupValidator>();
        services.AddMemoryCache();
        services.AddDistributedMemoryCache();
        services.AddCors();
        services.AddAntiforgery(opt => opt.HeaderName = "X-CSRF-TOKEN");

        // Enforce PascalCase for consistency between NuGet and NPM
        services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(opt =>
        {
            opt.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            opt.SerializerOptions.PropertyNamingPolicy = null; // Default PascalCase
            opt.SerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        });

        // Everything with zero ASP.NET Core dependency (DbContext, repositories,
        // AccountService/TokenService/AuthService, etc.) lives in Zhmdff.Auth.Infrastructure's
        // AddAuthPackageCore — safe for non-web consumers (mobile, console). This method only
        // adds the ASP.NET-only pieces (auth/authz/CORS/rate-limit/antiforgery/JSON options) on top.
        services.AddAuthPackageCore<TUser, TContext>(options);
        services.AddAuthAuthentication<TUser>(options);
        services.AddAuthAuthorization();

        if (options.RateLimit.EnableRateLimiting)
            services.AddAuthRateLimiting(options);

        return services;
    }

    private static void AddAuthAuthentication<TUser>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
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
                    ValidIssuer = options.Jwt.Issuer,
                    ValidAudience = options.Jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Jwt.SecretKey))
                };
            });

        // PostConfigure, because an app that sets its own Events would otherwise remove the check.
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opt =>
        {
            opt.Events ??= new JwtBearerEvents();
            var next = opt.Events.OnTokenValidated;
            opt.Events.OnTokenValidated = async context =>
            {
                if (await BelongsToActiveUserAsync<TUser>(context)) await next(context);
                else context.Fail("The account does not exist or is not active.");
            };
        });
    }

    /// <summary>A token stays valid until it expires, so the account is checked again on every request.</summary>
    private static async Task<bool> BelongsToActiveUserAsync<TUser>(TokenValidatedContext context) where TUser : BaseAuthUser
    {
        var claim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier) ?? context.Principal?.FindFirst("sub");
        // The emergency login has no user row, and an app can sign tokens for something other than a user.
        if (!Guid.TryParse(claim?.Value, out var userId) || userId == BaseAuthUser.EmergencyAccessUserId) return true;
        return await context.HttpContext.RequestServices.GetRequiredService<IUserRepository<TUser>>().IsActiveAsync(userId);
    }

    private static void AddAuthAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(opt =>
        {
            opt.AddPolicy("SuperAdminOnly", policy => policy.RequireRole(SuperAdminOptions.RoleName));
            opt.AddPolicy("AdminOrSuperAdmin", policy => policy.RequireRole("Admin", SuperAdminOptions.RoleName));
            opt.AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());
        });

        // Dynamic policy provider: resolves "permission:<name>" policies at runtime
        // so consumers can call .RequirePermission("orders.void") without pre-registering every permission.
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();
    }

    private static void AddAuthRateLimiting(this IServiceCollection services, AuthPackageOptions options)
    {
#if NET7_0_OR_GREATER
        services.AddRateLimiter(opt =>
        {
            // Endpoint name, not the URL: /AUTH/login and /auth/login reach the same route and must share a counter.
            opt.AddPolicy("AuthPolicy", context => RateLimitPartition.GetFixedWindowLimiter(
                $"{context.Connection.RemoteIpAddress}|{context.GetEndpoint()?.DisplayName}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.RateLimit.PermitLimit,
                    Window = TimeSpan.FromSeconds(options.RateLimit.WindowSeconds),
                    QueueLimit = options.RateLimit.QueueLimit
                }));
            opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });
#else
        RateLimitSupport.EnsureSupported(options);
#endif
    }
}
