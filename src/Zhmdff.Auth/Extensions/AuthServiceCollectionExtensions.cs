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
using System.Threading.Channels;
using System.Threading.RateLimiting;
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
        services.AddSingleton(options.Jwt);
        services.AddSingleton(options.Lockout);
        services.AddSingleton(options.Password);
        services.AddSingleton(options.Register);
        services.AddSingleton(options.RefreshToken);
        services.AddSingleton(options.PasswordReset);
        services.AddSingleton(options.SuperAdmin);
        services.AddSingleton(options.EmergencyAccess);
        services.AddSingleton(options.Database);
        services.AddSingleton(options.Audit);

        // Audit batch channel — singleton shared between DefaultAuditLogger (writer) and AuditFlushService (reader)
        services.AddSingleton(Channel.CreateUnbounded<AuditLog>(
            new UnboundedChannelOptions { SingleReader = true }));

        services.AddSingleton(options.OAuth);
        services.AddSingleton(options.Role);
        services.AddSingleton(options.SecurityHeaders);
        services.AddSingleton(options.Cors);
        services.AddSingleton(options.RateLimit);

        services.AddSingleton<EnvStartupValidator>();
        services.AddMemoryCache();
        services.AddDistributedMemoryCache();
        services.AddCors();
        services.AddAntiforgery(opt => opt.HeaderName = "X-CSRF-TOKEN");

        // Enforce PascalCase for consistency between NuGet and NPM
        services.ConfigureHttpJsonOptions(opt =>
        {
            opt.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            opt.SerializerOptions.PropertyNamingPolicy = null; // Default PascalCase
            opt.SerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        });

        services.AddAuthDbContext<TUser, TContext>(options);
        services.TryAddScoped<AuthDbContext<TUser>>(sp => sp.GetRequiredService<TContext>());
        services.TryAddScoped<IUnitOfWork<TUser>, UnitOfWork<TUser, TContext>>();
        services.AddAuthRepositories<TUser>(options);
        services.AddAuthServices<TUser>(options);
        services.AddAuthAuthentication(options);
        services.AddAuthAuthorization();

        if (options.RateLimit.EnableRateLimiting)
            services.AddAuthRateLimiting(options);

        return services;
    }

    private static void AddAuthDbContext<TUser, TContext>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
        where TContext : AuthDbContext<TUser>
    {
        if (services.Any(s => s.ServiceType == typeof(TContext)))
        {
            return;
        }

        services.AddDbContext<TContext>(db =>
        {
            var provider = options.Database.Provider.Trim().ToLowerInvariant();
            var connStr = options.Database.ConnectionString;
            var migrationsAssembly = options.Database.MigrationsAssembly;

            if (provider == "postgres")
            {
                db.UseNpgsql(connStr, b =>
                {
                    if (!string.IsNullOrEmpty(migrationsAssembly))
                        b.MigrationsAssembly(migrationsAssembly);
                });
            }
            else if (provider == "sqlite")
            {
                db.UseSqlite(connStr, b =>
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
    }

    private static void AddAuthRepositories<TUser>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        services.TryAddScoped<IRoleRepository, RoleRepository<TUser>>();
        services.TryAddScoped<IPermissionRepository, PermissionRepository<TUser>>();
        services.TryAddScoped<IPasswordResetOtpRepository, PasswordResetOtpRepository<TUser>>();
        services.TryAddScoped<IPasswordHistoryRepository, PasswordHistoryRepository<TUser>>();
    }

    private static void AddAuthServices<TUser>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IRegistrationPolicy<TUser>, DefaultRegistrationPolicy<TUser>>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        services.TryAddScoped<IPermissionResolver, DefaultPermissionResolver>();
        services.TryAddScoped<IUserClaimsEnricher, DefaultUserClaimsEnricher>();
        services.TryAddScoped<IClaimsTransformer, DefaultClaimsTransformer>();

        // Core Aggregate Dependency
        services.TryAddScoped<AuthServiceDependencies<TUser>>(sp => new AuthServiceDependencies<TUser>(
            sp.GetRequiredService<IUserRepository<TUser>>(),
            sp.GetRequiredService<IRefreshTokenRepository>(),
            sp.GetRequiredService<IPasswordResetOtpRepository>(),
            sp.GetRequiredService<IPasswordHistoryRepository>(),
            sp.GetRequiredService<IRoleRepository>(),
            sp.GetRequiredService<IAuditLogger>(),
            sp.GetRequiredService<IAuthEventHandler>(),
            sp.GetRequiredService<IPermissionResolver>(),
            sp.GetRequiredService<ITokenGenerator>(),
            sp.GetRequiredService<IPasswordHasher>(),
            sp.GetRequiredService<ILockoutPolicy>(),
            sp.GetRequiredService<IUnitOfWork<TUser>>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthPackageOptions>>()
        ));

        services.TryAddScoped<AccountService<TUser>>();
        services.TryAddScoped<TokenService<TUser>>();
        services.TryAddScoped<MfaService<TUser>>();
        services.TryAddScoped<ResetService<TUser>>();

        // Logging Decorators for internal services
        services.TryAddScoped<IAccountService<TUser>>(sp => 
            new AccountServiceLoggingDecorator<TUser>(sp.GetRequiredService<AccountService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));
        
        services.TryAddScoped<ITokenService<TUser>>(sp => 
            new TokenServiceLoggingDecorator<TUser>(sp.GetRequiredService<TokenService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));
            
        services.TryAddScoped<IMfaService<TUser>>(sp => 
            new MfaServiceLoggingDecorator<TUser>(sp.GetRequiredService<MfaService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));
            
        services.TryAddScoped<IResetService<TUser>>(sp => 
            new ResetServiceLoggingDecorator<TUser>(sp.GetRequiredService<ResetService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));

        if (options.PasswordReset.Enabled)
        {
            var provider = options.PasswordReset.MailProvider.ToLowerInvariant();
            if (provider == "brevo") services.TryAddScoped<IMailSender, BrevoMailSender>();
            else if (provider == "smtp") services.TryAddScoped<IMailSender, SmtpMailSender>();
            else if (provider == "gmail") services.TryAddScoped<IMailSender, GmailSmtpMailSender>();
            else services.TryAddScoped<IMailSender, MailgunMailSender>();

            var clientName = provider == "brevo" ? "Zhmdff.Auth.Brevo" : "Zhmdff.Auth.Mailgun";
            services.AddHttpClient(clientName);
        }

        // Main Facade with Logging
        services.AddScoped<AuthService<TUser>>();
        services.TryAddScoped<IAuthService<TUser>>(sp =>
        {
            var inner = sp.GetRequiredService<AuthService<TUser>>();
            return new AuthServiceLoggingDecorator<TUser>(inner);
        });

        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        if (options.OAuth.Enabled)
        {
            services.AddHttpClient();
            if (options.OAuth.Google.Enabled) services.AddScoped<IOAuthProvider, GoogleAuthProvider>();
            if (options.OAuth.GitHub.Enabled) services.AddScoped<IOAuthProvider, GitHubAuthProvider>();
            if (options.OAuth.Facebook.Enabled) services.AddScoped<IOAuthProvider, FacebookAuthProvider>();
            if (options.OAuth.Apple.Enabled) services.AddScoped<IOAuthProvider, AppleAuthProvider>();
        }

        services.AddHostedService<TokenCleanupService<TUser>>();
        if (options.Audit.EnableBatchLogging)
            services.AddHostedService<AuditFlushService>();
        if (options.SuperAdmin.CreateIfNotExists)
            services.AddHostedService<SuperAdminSeeder<TUser>>();
    }

    private static void AddAuthAuthentication(this IServiceCollection services, AuthPackageOptions options)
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
}
