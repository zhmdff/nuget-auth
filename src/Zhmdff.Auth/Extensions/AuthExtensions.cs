using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zhmdff.Auth;

/// <summary>
/// Main entry point for registering and configuring the Auth package.
/// This class delegates to specialized extension classes to maintain clean separation of concerns.
/// </summary>
public static class AuthExtensions
{
    /// <summary>
    /// Registers all necessary services for the Auth package.
    /// </summary>
    public static IServiceCollection AddAuthPackage<TUser>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
    {
        return services.AddAuthPackageInternal<TUser>(configuration, configureOptions);
    }

    /// <summary>
    /// Registers all necessary services for the Auth package with a custom DbContext.
    /// </summary>
    public static IServiceCollection AddAuthPackage<TUser, TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthPackageOptions>? configureOptions = null)
        where TUser : BaseAuthUser, new()
        where TContext : AuthDbContext<TUser>
    {
        return services.AddAuthPackageInternal<TUser, TContext>(configuration, configureOptions);
    }

    /// <summary>
    /// Configures the Auth package middleware in the application pipeline.
    /// </summary>
    public static WebApplication UseAuthPackage<TUser>(
        this WebApplication app,
        bool applyMigrationsOnStartup = false)
        where TUser : BaseAuthUser, new()
    {
        return app.UseAuthPackageInternal<TUser>(applyMigrationsOnStartup);
    }

    /// <summary>
    /// Maps the Auth package API endpoints.
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : BaseAuthUser, new()
    {
        return endpoints.MapAuthEndpointsInternal<TUser>();
    }
}
