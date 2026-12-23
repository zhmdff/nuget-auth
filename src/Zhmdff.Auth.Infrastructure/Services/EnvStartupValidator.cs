using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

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
        
        var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") 
                  ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        
        if (string.Equals(env, "Production", StringComparison.OrdinalIgnoreCase) && 
            (_options.Jwt.SecretKey.Contains("example", StringComparison.OrdinalIgnoreCase) || 
             _options.Jwt.SecretKey.Length < 32))
        {
            errors.Add("AUTH_JWT_SECRET is insecure for Production. It must be at least 32 characters and must not contain 'example'.");
        }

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

        // SuperAdmin credentials required only when seeding is requested.
        // Restricted/Solo presets with CreateIfNotExists=false is valid — the consumer supplies the superadmin
        // through other means (e.g. cloud sync to an offline agent).
        if (_options.SuperAdmin.CreateIfNotExists)
        {
            var hasIdentifier = !string.IsNullOrWhiteSpace(_options.SuperAdmin.Username)
                             || !string.IsNullOrWhiteSpace(_options.SuperAdmin.Email);
            if (!hasIdentifier)
                errors.Add("AUTH_SUPERADMIN_USERNAME or AUTH_SUPERADMIN_EMAIL is required when CreateIfNotExists=true.");
            if (string.IsNullOrWhiteSpace(_options.SuperAdmin.Password))
                errors.Add("AUTH_SUPERADMIN_PASSWORD is required when CreateIfNotExists=true.");
        }
        else if (_options.Preset == AuthPreset.Restricted || _options.Preset == AuthPreset.Solo)
        {
            _logger.LogWarning(
                "[EnvValidator] Preset={Preset} with CreateIfNotExists=false — ensure a SuperAdmin user exists through other means.",
                _options.Preset);
        }

        // Emergency access
        if (_options.EmergencyAccess.Enabled && string.IsNullOrWhiteSpace(_options.EmergencyAccess.Key))
            errors.Add("AUTH_EMERGENCY_ACCESS_ENABLED=true but AUTH_EMERGENCY_ACCESS_KEY is not set.");
        if (_options.EmergencyAccess.Enabled && !_options.EmergencyAccess.AllowedIps.Any())
            errors.Add("AUTH_EMERGENCY_ACCESS_ENABLED=true but no emergency allow-list is configured. Set AUTH_EMERGENCY_ACCESS_ALLOWED_IPS.");

        // OAuth Authentication
        if (_options.OAuth.Enabled)
        {
            // Google
            if (_options.OAuth.Google.Enabled)
            {
                if (string.IsNullOrWhiteSpace(_options.OAuth.Google.ClientId))
                    errors.Add("Google OAuth is enabled but AUTH_GOOGLE_CLIENT_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Google.ClientSecret))
                    errors.Add("Google OAuth is enabled but AUTH_GOOGLE_CLIENT_SECRET is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Google.RedirectUri) && string.IsNullOrWhiteSpace(_options.BackendUrl))
                    errors.Add("Google OAuth is enabled but neither AUTH_GOOGLE_REDIRECT_URI nor AUTH_BACKEND_URL is set.");
            }

            // GitHub
            if (_options.OAuth.GitHub.Enabled)
            {
                if (string.IsNullOrWhiteSpace(_options.OAuth.GitHub.ClientId))
                    errors.Add("GitHub OAuth is enabled but AUTH_GITHUB_CLIENT_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.GitHub.ClientSecret))
                    errors.Add("GitHub OAuth is enabled but AUTH_GITHUB_CLIENT_SECRET is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.GitHub.RedirectUri) && string.IsNullOrWhiteSpace(_options.BackendUrl))
                    errors.Add("GitHub OAuth is enabled but neither AUTH_GITHUB_REDIRECT_URI nor AUTH_BACKEND_URL is set.");
            }

            // Facebook
            if (_options.OAuth.Facebook.Enabled)
            {
                if (string.IsNullOrWhiteSpace(_options.OAuth.Facebook.ClientId))
                    errors.Add("Facebook OAuth is enabled but AUTH_FACEBOOK_CLIENT_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Facebook.ClientSecret))
                    errors.Add("Facebook OAuth is enabled but AUTH_FACEBOOK_CLIENT_SECRET is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Facebook.RedirectUri) && string.IsNullOrWhiteSpace(_options.BackendUrl))
                    errors.Add("Facebook OAuth is enabled but neither AUTH_FACEBOOK_REDIRECT_URI nor AUTH_BACKEND_URL is set.");
            }

            // Apple
            if (_options.OAuth.Apple.Enabled)
            {
                if (string.IsNullOrWhiteSpace(_options.OAuth.Apple.ClientId))
                    errors.Add("Apple OAuth is enabled but AUTH_APPLE_CLIENT_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Apple.TeamId))
                    errors.Add("Apple OAuth is enabled but AUTH_APPLE_TEAM_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Apple.KeyId))
                    errors.Add("Apple OAuth is enabled but AUTH_APPLE_KEY_ID is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Apple.PrivateKey))
                    errors.Add("Apple OAuth is enabled but AUTH_APPLE_PRIVATE_KEY is not set.");
                if (string.IsNullOrWhiteSpace(_options.OAuth.Apple.RedirectUri) && string.IsNullOrWhiteSpace(_options.BackendUrl))
                    errors.Add("Apple OAuth is enabled but neither AUTH_APPLE_REDIRECT_URI nor AUTH_BACKEND_URL is set.");
                if (!string.IsNullOrWhiteSpace(_options.OAuth.Apple.NativeClientId) && string.IsNullOrWhiteSpace(_options.OAuth.TokenEncryptionKey))
                    errors.Add("AUTH_APPLE_NATIVE_CLIENT_ID is set but AUTH_TOKEN_ENCRYPTION_KEY is not.");
            }

            if (!string.IsNullOrWhiteSpace(_options.OAuth.TokenEncryptionKey) && !ProviderTokenProtector.IsValidKey(_options.OAuth.TokenEncryptionKey))
            {
                errors.Add("AUTH_TOKEN_ENCRYPTION_KEY must be 32 random bytes in base64.");
            }
        }

        // Mail Provider Validation (Warning only)
        if (_options.PasswordReset.Enabled || _options.EmailConfirmation.Enabled)
        {
            var provider = _options.PasswordReset.MailProvider.ToLowerInvariant();

            if (provider == "mailgun")
            {
                if (string.IsNullOrWhiteSpace(_options.PasswordReset.MailgunDomain))
                    _logger.LogWarning("[EnvValidator] AUTH_MAILGUN_DOMAIN is not set. Password reset and email confirmation will not work.");

                if (string.IsNullOrWhiteSpace(_options.PasswordReset.MailgunApiKey))
                    _logger.LogWarning("[EnvValidator] AUTH_MAILGUN_API_KEY is not set. Password reset and email confirmation will not work.");
            }
            else if (provider == "brevo")
            {
                if (string.IsNullOrWhiteSpace(_options.PasswordReset.BrevoApiKey))
                    _logger.LogWarning("[EnvValidator] AUTH_BREVO_API_KEY is not set. Password reset and email confirmation will not work.");
            }
            else if (provider == "smtp" || provider == "gmail")
            {
                if (string.IsNullOrWhiteSpace(_options.PasswordReset.Smtp.Host))
                    _logger.LogWarning("[EnvValidator] AUTH_SMTP_HOST is not set. Password reset and email confirmation will not work.");
            }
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
