using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Antiforgery;

namespace Zhmdff.Auth;

public static class AuthMiddlewareExtensions
{
    public static WebApplication UseAuthPackageInternal<TUser>(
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
                    throw new InvalidOperationException("AuthPackage: Database tables are missing. Migrations need to be generated.", ex);
                }
            }
        }

        var options = app.Services.GetRequiredService<IOptions<AuthPackageOptions>>().Value;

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
            app.UseCors(b => b.WithOrigins(options.Cors.AllowedOrigins.ToArray()).AllowAnyHeader().AllowAnyMethod().AllowCredentials());
        }
        else if (!string.IsNullOrEmpty(options.FrontendUrl))
        {
            app.UseCors(b => b.WithOrigins(options.FrontendUrl).AllowAnyHeader().AllowAnyMethod().AllowCredentials());
        }

#if NET7_0_OR_GREATER
        if (options.RateLimit.EnableRateLimiting)
        {
            app.UseRateLimiter();
        }
#else
        RateLimitSupport.EnsureSupported(options);
#endif

        if (options.EmergencyAccess.Enabled)
        {
            app.UseEmergencyAccess<TUser>();
        }

#if NET8_0_OR_GREATER
        app.UseAntiforgery();
#endif

        if (options.SecurityHeaders.Enable)
        {
            app.Use(async (context, next) =>
            {
                // Mobile clients use no cookies, so there is nothing for an antiforgery token to protect.
                var requestToken = AuthEndpointExtensions.IsMobileClient(context)
                    ? null
                    : context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context).RequestToken;
                if (requestToken != null)
                {
                    context.Response.Cookies.Append("XSRF-TOKEN", requestToken, new CookieOptions
                    {
                        HttpOnly = false,
                        Secure = options.Cookie.Secure,
                        SameSite = SameSiteMode.Lax
                    });
                }

                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["X-XSS-Protection"] = "1; mode=block";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
                if (!string.IsNullOrWhiteSpace(options.SecurityHeaders.ContentSecurityPolicy))
                    headers["Content-Security-Policy"] = options.SecurityHeaders.ContentSecurityPolicy;
                await next();
            });
        }

        return app;
    }
}
