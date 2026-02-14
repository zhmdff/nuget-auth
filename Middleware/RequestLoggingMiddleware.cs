using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace AuthPackage.Middleware
{
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var ipAddress = context.Connection.RemoteIpAddress?.ToString();
            var userAgent = context.Request.Headers["User-Agent"].ToString();
            var method = context.Request.Method;
            var path = context.Request.Path;

            _logger.LogInformation("Request: {Method} {Path} from {IpAddress} - {UserAgent}", 
                method, path, ipAddress, userAgent);

            await _next(context);

            _logger.LogInformation("Response: {StatusCode} for {Method} {Path}", 
                context.Response.StatusCode, method, path);
        }
    }
}
