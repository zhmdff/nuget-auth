using AuthPackage.Core.Entities;
using AuthPackage.Core.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AuthPackage.EmergencyAccess;

/// <summary>
/// Middleware that intercepts the X-Auth-Emergency header and issues a short-lived (5 min) SuperAdmin JWT.
/// Must be registered BEFORE UseAuthentication() in the middleware pipeline.
/// Only activates when AUTH_EMERGENCY_ACCESS_ENABLED=true.
/// Every use is audited regardless of success or failure.
/// </summary>
public class EmergencyAccessMiddleware<TUser> where TUser : BaseAuthUser, new()
{
    private readonly RequestDelegate _next;
    private readonly ILogger<EmergencyAccessMiddleware<TUser>> _logger;

    public EmergencyAccessMiddleware(RequestDelegate next, ILogger<EmergencyAccessMiddleware<TUser>> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("X-Auth-Emergency", out var keyHeader))
        {
            var authService = context.RequestServices.GetRequiredService<IAuthService<TUser>>();
            var ip = context.Connection.RemoteIpAddress?.ToString();
            var ua = context.Request.Headers["User-Agent"].ToString();
            var metadata = new RequestMetadata(ip, ua);

            var result = await authService.EmergencyLoginAsync(keyHeader!, metadata);

            if (result.Success)
            {
                _logger.LogCritical("[EMERGENCY ACCESS] Token issued to IP={IP}", ip);
                context.Response.StatusCode = 200;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new
                {
                    result.AccessToken,
                    ExpiresInMinutes = 5,
                    Warning = "This is an emergency access token. All usage is audited."
                });
                return;
            }
            else
            {
                _logger.LogWarning("[EMERGENCY ACCESS] Failed attempt from IP={IP}: {Reason}", ip, result.ErrorMessage);
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { error = result.ErrorMessage });
                return;
            }
        }

        await _next(context);
    }
}

/// <summary>
/// Extension method to register the emergency access middleware.
/// </summary>
public static class EmergencyAccessMiddlewareExtensions
{
    public static IApplicationBuilder UseEmergencyAccess<TUser>(this IApplicationBuilder app)
        where TUser : BaseAuthUser, new()
    {
        return app.UseMiddleware<EmergencyAccessMiddleware<TUser>>();
    }
}
