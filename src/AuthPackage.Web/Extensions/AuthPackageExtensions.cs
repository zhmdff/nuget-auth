using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using AuthPackage.Core.Options;
using AuthPackage.Infrastructure.Data;
using AuthPackage.Infrastructure.Repositories;
using AuthPackage.Infrastructure.Services;
using AuthPackage.Infrastructure.Strategies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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

namespace AuthPackage.Web.Extensions;

public static class AuthPackageExtensions
{
    public static IServiceCollection AddAuthPackage<TUser>(this IServiceCollection services, Action<AuthPackageOptions> configureOptions)
        where TUser : BaseAuthUser, new()
    {
        var options = new AuthPackageOptions();
        configureOptions(options);
        services.Configure(configureOptions);

        // Core & Infrastructure Defaults
        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        
        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        
        services.TryAddScoped<IAuthService<TUser>, AuthService<TUser>>();

        // Background Services
        services.AddHostedService<TokenCleanupService<TUser>>();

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
                    ValidIssuer = options.Jwt.Issuer,
                    ValidAudience = options.Jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Jwt.SecretKey))
                };
            });

        // Policies
        services.AddAuthorization(opt =>
        {
            opt.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin", "SuperAdmin"));
            opt.AddPolicy("SuperAdminOnly", policy => policy.RequireRole("SuperAdmin"));
            opt.AddPolicy("AtLeastLevel2", policy => policy.RequireClaim("AdminLevel", "2", "3", "4", "5"));
        });

        // Rate Limiting
        if (options.RateLimit.EnableRateLimiting)
        {
            services.AddRateLimiter(opt =>
            {
                opt.AddFixedWindowLimiter("AuthPolicy", fix =>
                {
                    fix.PermitLimit = options.RateLimit.PermitLimit;
                    fix.Window = TimeSpan.FromSeconds(options.RateLimit.WindowSeconds);
                    fix.QueueLimit = options.RateLimit.QueueLimit;
                    fix.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                });
                
                opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            });
        }

        return services;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        var group = endpoints.MapGroup("/auth").WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());
        
        var options = endpoints.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthPackageOptions>>().Value;
        if (options.RateLimit.EnableRateLimiting)
        {
            group.RequireRateLimiting("AuthPolicy");
        }

        group.MapPost("/register", async (RegisterRequest request, IAuthService<TUser> authService, HttpContext context, Microsoft.Extensions.Options.IOptions<AuthPackageOptions> options) =>
        {
            var metadata = new RequestMetadata(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"]);
            var result = await authService.RegisterAsync(request, metadata);
            
            if (result.Success && options.Value.Cookie.UseCookies && result.RefreshToken != null)
            {
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, options.Value);
            }

            return result.Success ? Results.Ok(result) : Results.BadRequest(result.ErrorMessage);
        });

        group.MapPost("/login", async (LoginRequest request, IAuthService<TUser> authService, HttpContext context, Microsoft.Extensions.Options.IOptions<AuthPackageOptions> options) =>
        {
            var metadata = new RequestMetadata(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"]);
            var result = await authService.LoginAsync(request, metadata);
            
            if (result.Success && options.Value.Cookie.UseCookies && result.RefreshToken != null)
            {
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, options.Value);
            }

            return result.Success ? Results.Ok(result) : Results.BadRequest(result.ErrorMessage);
        });

        group.MapPost("/refresh", async (IAuthService<TUser> authService, HttpContext context, Microsoft.Extensions.Options.IOptions<AuthPackageOptions> options) =>
        {
            string? refreshToken = null;
            if (options.Value.Cookie.UseCookies)
            {
                context.Request.Cookies.TryGetValue(options.Value.Cookie.CookieName, out refreshToken);
            }

            if (string.IsNullOrEmpty(refreshToken))
            {
                try {
                    var body = await context.Request.ReadFromJsonAsync<RefreshRequest>();
                    refreshToken = body?.RefreshToken;
                } catch { }
            }

            if (string.IsNullOrEmpty(refreshToken)) return Results.BadRequest("Refresh token missing");

            var metadata = new RequestMetadata(context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers["User-Agent"]);
            var result = await authService.RefreshTokenAsync(refreshToken, metadata);
            
            if (result.Success && options.Value.Cookie.UseCookies && result.RefreshToken != null)
            {
                AppendRefreshTokenCookie(context.Response, result.RefreshToken, options.Value);
            }

            return result.Success ? Results.Ok(result) : Results.BadRequest(result.ErrorMessage);
        });

        group.MapPost("/logout", async (IAuthService<TUser> authService, HttpContext context, Microsoft.Extensions.Options.IOptions<AuthPackageOptions> options) =>
        {
            string? refreshToken = null;
            if (options.Value.Cookie.UseCookies)
            {
                context.Request.Cookies.TryGetValue(options.Value.Cookie.CookieName, out refreshToken);
                context.Response.Cookies.Delete(options.Value.Cookie.CookieName);
            }

            if (!string.IsNullOrEmpty(refreshToken))
            {
                await authService.LogoutAsync(refreshToken);
            }

            return Results.Ok();
        });

        return endpoints;
    }

    private static void AppendRefreshTokenCookie(HttpResponse response, string token, AuthPackageOptions options)
    {
        var cookieOptions = new Microsoft.AspNetCore.Http.CookieOptions
        {
            HttpOnly = options.Cookie.HttpOnly,
            Secure = options.Cookie.Secure,
            SameSite = options.Cookie.SameSite.ToLower() switch
            {
                "strict" => SameSiteMode.Strict,
                "lax" => SameSiteMode.Lax,
                "none" => SameSiteMode.None,
                _ => SameSiteMode.Lax
            },
            Expires = DateTimeOffset.UtcNow.AddDays(options.RefreshToken.ExpiryDays),
            IsEssential = true
        };
        response.Cookies.Append(options.Cookie.CookieName, token, cookieOptions);
    }
}

public record RefreshRequest(string RefreshToken);
public record LogoutRequest(string RefreshToken);
