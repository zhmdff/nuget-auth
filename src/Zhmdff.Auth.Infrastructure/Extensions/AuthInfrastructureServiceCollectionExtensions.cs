using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Zhmdff.Auth;

/// <summary>
/// Registers the auth/account/token services, repositories, and DbContext —
/// everything AddAuthPackage needs that has zero ASP.NET Core dependency.
/// Safe for non-web consumers (mobile, console). AddAuthPackage (Zhmdff.Auth,
/// which carries FrameworkReference Microsoft.AspNetCore.App) calls this first,
/// then layers ASP.NET-only registrations (authentication, authorization, CORS,
/// rate limiting, antiforgery, HTTP JSON options) on top.
/// </summary>
public static class AuthInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddAuthPackageCore<TUser>(
        this IServiceCollection services,
        AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
        => services.AddAuthPackageCore<TUser, AuthDbContext<TUser>>(options);

    public static IServiceCollection AddAuthPackageCore<TUser, TContext>(
        this IServiceCollection services,
        AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
        where TContext : AuthDbContext<TUser>
    {
        services.AddSingleton(options.Jwt);
        services.AddSingleton(options.Lockout);
        services.AddSingleton(options.Password);
        services.AddSingleton(options.Register);
        services.AddSingleton(options.RefreshToken);
        services.AddSingleton(options.DeviceTrust);
        services.AddSingleton(options.PasswordReset);
        services.AddSingleton(options.SuperAdmin);
        services.AddSingleton(options.EmergencyAccess);
        services.AddSingleton(options.Database);
        services.AddSingleton(options.Audit);
        services.AddSingleton(options.OAuth);
        services.AddSingleton(options.Role);

        // Audit batch channel — singleton shared between DefaultAuditLogger (writer) and AuditFlushService (reader)
        services.AddSingleton(Channel.CreateUnbounded<AuditLog>(
            new UnboundedChannelOptions { SingleReader = true }));

        services.AddAuthDbContextCore<TUser, TContext>(options);
        services.TryAddScoped<AuthDbContext<TUser>>(sp => sp.GetRequiredService<TContext>());
        services.TryAddScoped<IUnitOfWork<TUser>, UnitOfWork<TUser, TContext>>();
        services.AddAuthRepositoriesCore<TUser>();
        services.AddAuthServicesCore<TUser>(options);

        return services;
    }

    private static void AddAuthDbContextCore<TUser, TContext>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
        where TContext : AuthDbContext<TUser>
    {
        // Before the early return: the option also applies to a context the app registered itself.
        AuthDbContext<TUser>.ExcludeSoftDeletedFromUniqueIndexes = options.Database.ExcludeSoftDeletedFromUniqueIndexes;

        if (services.Any(s => s.ServiceType == typeof(TContext)))
            return;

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

    private static void AddAuthRepositoriesCore<TUser>(this IServiceCollection services)
        where TUser : BaseAuthUser, new()
    {
        services.TryAddScoped<IUserRepository<TUser>, UserRepository<TUser>>();
        services.TryAddScoped<IRefreshTokenRepository, RefreshTokenRepository<TUser>>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository<TUser>>();
        services.TryAddScoped<IRoleRepository, RoleRepository<TUser>>();
        services.TryAddScoped<IPermissionRepository, PermissionRepository<TUser>>();
        services.TryAddScoped<IPasswordResetOtpRepository, PasswordResetOtpRepository<TUser>>();
        services.TryAddScoped<IPasswordHistoryRepository, PasswordHistoryRepository<TUser>>();
        services.TryAddScoped<IDeviceTrustTokenRepository, DeviceTrustTokenRepository<TUser>>();
    }

    private static void AddAuthServicesCore<TUser>(this IServiceCollection services, AuthPackageOptions options)
        where TUser : BaseAuthUser, new()
    {
        services.TryAddScoped<ITokenGenerator, TokenGenerator>();
        services.TryAddScoped<IOneTimeTicketStore, OneTimeTicketStore>();
        services.TryAddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.TryAddScoped<ILockoutPolicy, DefaultLockoutPolicy>();
        services.TryAddScoped<IRegistrationPolicy<TUser>, DefaultRegistrationPolicy<TUser>>();
        services.TryAddScoped<IAuditLogger, DefaultAuditLogger>();
        services.TryAddScoped<IAuthEventHandler, DefaultAuthEventHandler>();
        services.TryAddScoped<IPermissionResolver, DefaultPermissionResolver>();
        services.TryAddScoped<IUserClaimsEnricher, DefaultUserClaimsEnricher>();
        services.TryAddScoped<IClaimsTransformer, DefaultClaimsTransformer>();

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
        services.TryAddScoped<AccountDeletionService<TUser>>();
        services.TryAddSingleton<RecentlyErasedUsers>();

        services.TryAddScoped<IAccountService<TUser>>(sp =>
            new AccountServiceLoggingDecorator<TUser>(sp.GetRequiredService<AccountService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));

        services.TryAddScoped<ITokenService<TUser>>(sp =>
            new TokenServiceLoggingDecorator<TUser>(sp.GetRequiredService<TokenService<TUser>>(), sp.GetRequiredService<IAuditLogger>(), sp.GetRequiredService<AuditOptions>()));

        services.TryAddScoped<IMfaService<TUser>>(sp =>
            new MfaServiceLoggingDecorator<TUser>(sp.GetRequiredService<MfaService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));

        services.TryAddScoped<IResetService<TUser>>(sp =>
            new ResetServiceLoggingDecorator<TUser>(sp.GetRequiredService<ResetService<TUser>>(), sp.GetRequiredService<IAuditLogger>()));

        services.TryAddScoped<IAuthEmailTemplates, DefaultAuthEmailTemplates>();
        if (options.PasswordReset.Enabled || options.EmailConfirmation.Enabled)
        {
            var provider = options.PasswordReset.MailProvider.ToLowerInvariant();
            if (provider == "brevo") services.TryAddScoped<IMailSender, BrevoMailSender>();
            else if (provider == "smtp") services.TryAddScoped<IMailSender, SmtpMailSender>();
            else if (provider == "gmail") services.TryAddScoped<IMailSender, GmailSmtpMailSender>();
            else services.TryAddScoped<IMailSender, MailgunMailSender>();

            var clientName = provider == "brevo" ? "Zhmdff.Auth.Brevo" : "Zhmdff.Auth.Mailgun";
            services.AddHttpClient(clientName);
        }

        services.AddScoped<AuthService<TUser>>();
        services.TryAddScoped<IAuthService<TUser>>(sp =>
        {
            var inner = sp.GetRequiredService<AuthService<TUser>>();
            return new AuthServiceLoggingDecorator<TUser>(inner);
        });

        services.TryAddScoped<IAdminService, AdminService<TUser>>();

        services.AddHttpClient();
        services.TryAddSingleton<ProviderTokenProtector>();
        services.TryAddSingleton<SocialIdTokenValidator>(_ => new SocialIdTokenValidator());
        services.TryAddScoped<AppleTokenClient>();
        services.TryAddScoped<ISocialTokenVerifier, SocialTokenVerifier>();

        if (options.OAuth.Enabled)
        {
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
}
