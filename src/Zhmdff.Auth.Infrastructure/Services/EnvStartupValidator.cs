
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

/// <summary>
/// Validates required environment variables on startup.
/// Throws InvalidOperationException to fail-fast if critical config is missing.
/// </summary>
public class EnvStartupValidator
{
    private readonly AuthPackageOptions _options;
    private readonly ILogger<EnvStartupValidator> _logger;

    public EnvStartupValidator(IOptions<AuthPackageOptions> options, ILogger<EnvStartupValidator> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public void Validate()
    {
        var errors = new List<string>();

        // JWT
        if (string.IsNullOrWhiteSpace(_options.Jwt.SecretKey))
            errors.Add("AUTH_JWT_SECRET is required but not set.");

        if (string.IsNullOrWhiteSpace(_options.Jwt.Issuer))
            errors.Add("AUTH_JWT_ISSUER is required but not set.");

        if (string.IsNullOrWhiteSpace(_options.Jwt.Audience))
            errors.Add("AUTH_JWT_AUDIENCE is required but not set.");

        // Database
        if (string.IsNullOrWhiteSpace(_options.Database.Provider))
            errors.Add("AUTH_DB_PROVIDER is required but not set (postgres | mssql).");

        if (string.IsNullOrWhiteSpace(_options.Database.ConnectionString))
            errors.Add("AUTH_DB_CONNECTION_STRING is required but not set.");

        // ENV Secret
        if (string.IsNullOrWhiteSpace(_options.EnvSecret))
            errors.Add("AUTH_ENV_SECRET is required but not set.");

        // Project ID (warning, not failure)
        if (string.IsNullOrWhiteSpace(_options.ProjectId))
            _logger.LogWarning("[EnvValidator] AUTH_PROJECT_ID is not set. Multi-project isolation will not work.");

        // Frontend URL (required for OAuth redirects, email links, and post-login redirects)
        if (string.IsNullOrWhiteSpace(_options.FrontendUrl))
            errors.Add("AUTH_FRONTEND_URL is required but not set. This is used for OAuth post-login redirects, email links, and CORS defaults.");

        // SuperAdmin credentials (required when CreateIfNotExists is true)
        if (_options.SuperAdmin.CreateIfNotExists)
        {
            if (string.IsNullOrWhiteSpace(_options.SuperAdmin.Username))
                errors.Add("AUTH_SUPERADMIN_USERNAME is required when AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true.");
            if (string.IsNullOrWhiteSpace(_options.SuperAdmin.Email))
                errors.Add("AUTH_SUPERADMIN_EMAIL is required when AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true.");
            if (string.IsNullOrWhiteSpace(_options.SuperAdmin.Password))
                errors.Add("AUTH_SUPERADMIN_PASSWORD is required when AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS=true.");
        }

        // Emergency access
        if (_options.EmergencyAccess.Enabled && string.IsNullOrWhiteSpace(_options.EmergencyAccess.Key))
            errors.Add("AUTH_EMERGENCY_ACCESS_ENABLED=true but AUTH_EMERGENCY_ACCESS_KEY is not set.");

        // Google Authentication
        if (_options.Google.Enabled)
        {
            if (string.IsNullOrWhiteSpace(_options.Google.ClientId))
                errors.Add("AUTH_GOOGLE_ENABLED=true but AUTH_GOOGLE_CLIENT_ID is not set.");

            if (string.IsNullOrWhiteSpace(_options.Google.ClientSecret))
                errors.Add("AUTH_GOOGLE_ENABLED=true but AUTH_GOOGLE_CLIENT_SECRET is not set.");

            // Backend URL is required for OAuth unless redirect URI is explicitly set
            if (string.IsNullOrWhiteSpace(_options.Google.RedirectUri) && string.IsNullOrWhiteSpace(_options.BackendUrl))
                errors.Add("AUTH_GOOGLE_ENABLED=true but neither AUTH_GOOGLE_REDIRECT_URI nor AUTH_BACKEND_URL is set. One of these is required to construct the OAuth callback URL.");
        }

        // Mailgun (Warning only - only check if password reset is enabled and mailgun is the provider)
        if (_options.PasswordReset.Enabled && 
            _options.PasswordReset.MailProvider.Equals("mailgun", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(_options.PasswordReset.MailgunDomain))
                _logger.LogWarning("[EnvValidator] AUTH_MAILGUN_DOMAIN is not set. Forgot password features will not work.");

            if (string.IsNullOrWhiteSpace(_options.PasswordReset.MailgunApiKey))
                _logger.LogWarning("[EnvValidator] AUTH_MAILGUN_API_KEY is not set. Forgot password features will not work.");
        }

        if (errors.Any())
        {
            var message = string.Join(Environment.NewLine, errors.Select(e => $"  - {e}"));
            _logger.LogCritical("[EnvValidator] Application startup failed due to missing required configuration:{NewLine}{Errors}",
                Environment.NewLine, message);

            // Skip throwing if we are in design-time (migrations)
            if (IsDesignTime())
            {
                _logger.LogWarning("[EnvValidator] Skipping exception throw because we are in Design-Time (Migrations).");
                return;
            }

            throw new InvalidOperationException(
                $"AuthPackage startup validation failed:{Environment.NewLine}{message}");
        }

        _logger.LogInformation("[EnvValidator] All required environment variables are present.");
    }

    private static bool IsDesignTime()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        return assemblies.Any(a => a.FullName?.Contains("Microsoft.EntityFrameworkCore.Design") == true);
    }
}
