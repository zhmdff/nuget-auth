using AuthPackage.Entities;
using AuthPackage.Interfaces;
using AuthPackage.Middleware;
using AuthPackage.Options;
using AuthPackage.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace AuthPackage.Extensions
{
    public static class AuthPackageExtensions
    {
        /// <summary>
        /// Adds AuthPackage services to the service collection
        /// </summary>
        public static IServiceCollection AddAuthPackage<TUser>(
            this IServiceCollection services,
            IConfiguration configuration,
            string configSection = "AuthPackage")
            where TUser : BaseUser, new()
        {
            // Bind configuration
            services.Configure<AuthPackageOptions>(configuration.GetSection(configSection));
            var options = configuration.GetSection(configSection).Get<AuthPackageOptions>() 
                ?? throw new InvalidOperationException($"Configuration section '{configSection}' not found");

            // Register services
            services.AddScoped<ITokenService, TokenService>();
            services.AddScoped<IAuthService<TUser>, AuthService<TUser>>();

            // Add JWT Authentication
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(jwtOptions =>
                {
                    var key = Encoding.UTF8.GetBytes(options.JwtSettings.Secret);
                    jwtOptions.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(key),
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidIssuer = options.JwtSettings.Issuer,
                        ValidAudience = options.JwtSettings.Audience,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero
                    };
                });

            services.AddAuthorization();

            return services;
        }

        /// <summary>
        /// Adds AuthPackage middleware to the application pipeline
        /// </summary>
        public static IApplicationBuilder UseAuthPackage(this IApplicationBuilder app)
        {
            app.UseMiddleware<ExceptionHandlingMiddleware>();
            app.UseMiddleware<RequestLoggingMiddleware>();
            
            app.UseAuthentication();
            app.UseAuthorization();

            return app;
        }

        /// <summary>
        /// Adds token cleanup background service
        /// </summary>
        public static IServiceCollection AddTokenCleanupService<TUser>(this IServiceCollection services)
            where TUser : BaseUser
        {
            services.AddHostedService<TokenCleanupService<TUser>>();
            return services;
        }
    }
}
