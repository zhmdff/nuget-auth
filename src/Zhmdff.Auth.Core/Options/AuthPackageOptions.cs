using Microsoft.Extensions.Configuration;

namespace Zhmdff.Auth;

public class AuthPackageOptions
{
    public static void BindFromEnvironment(AuthPackageOptions opt, IConfiguration config)
    {
        // JWT
        var jwtSecret = config["AUTH_JWT_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_SECRET");
        if (!string.IsNullOrEmpty(jwtSecret)) opt.Jwt.SecretKey = jwtSecret;

        var jwtIssuer = config["AUTH_JWT_ISSUER"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_ISSUER");
        if (!string.IsNullOrEmpty(jwtIssuer)) opt.Jwt.Issuer = jwtIssuer;

        var jwtAudience = config["AUTH_JWT_AUDIENCE"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_AUDIENCE");
        if (!string.IsNullOrEmpty(jwtAudience)) opt.Jwt.Audience = jwtAudience;

        if (int.TryParse(
            config["AUTH_JWT_EXP_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_JWT_EXP_MINUTES"),
            out var jwtExp)) opt.Jwt.ExpiryMinutes = jwtExp;

        // Refresh Token
        if (int.TryParse(
            config["AUTH_REFRESH_TOKEN_EXP_DAYS"] ?? Environment.GetEnvironmentVariable("AUTH_REFRESH_TOKEN_EXP_DAYS"),
            out var rtDays)) opt.RefreshToken.ExpiryDays = rtDays;

        if (int.TryParse(
            config["AUTH_TOKEN_CLEANUP_INTERVAL_HOURS"] ?? Environment.GetEnvironmentVariable("AUTH_TOKEN_CLEANUP_INTERVAL_HOURS"),
            out var cleanupHours)) opt.RefreshToken.TokenCleanupIntervalHours = cleanupHours;

        // Database
        var dbProvider = config["AUTH_DB_PROVIDER"] ?? Environment.GetEnvironmentVariable("AUTH_DB_PROVIDER");
        if (!string.IsNullOrEmpty(dbProvider)) opt.Database.Provider = dbProvider;

        var dbConnStr = config["AUTH_DB_CONNECTION_STRING"] ?? Environment.GetEnvironmentVariable("AUTH_DB_CONNECTION_STRING");
        if (!string.IsNullOrEmpty(dbConnStr)) opt.Database.ConnectionString = dbConnStr;

        var dbMigAsm = config["AUTH_DB_MIGRATIONS_ASSEMBLY"] ?? Environment.GetEnvironmentVariable("AUTH_DB_MIGRATIONS_ASSEMBLY");
        if (!string.IsNullOrEmpty(dbMigAsm)) opt.Database.MigrationsAssembly = dbMigAsm;

        // SuperAdmin
        var saUser = config["AUTH_SUPERADMIN_USERNAME"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_USERNAME");
        if (!string.IsNullOrEmpty(saUser)) opt.SuperAdmin.Username = saUser;

        var saEmail = config["AUTH_SUPERADMIN_EMAIL"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_EMAIL");
        if (!string.IsNullOrEmpty(saEmail)) opt.SuperAdmin.Email = saEmail;

        var saPhone = config["AUTH_SUPERADMIN_PHONE"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_PHONE");
        if (!string.IsNullOrEmpty(saPhone)) opt.SuperAdmin.Phone = saPhone;

        var saPass = config["AUTH_SUPERADMIN_PASSWORD"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_PASSWORD");
        if (!string.IsNullOrEmpty(saPass)) opt.SuperAdmin.Password = saPass;

        var saCreate = config["AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS"] ?? Environment.GetEnvironmentVariable("AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS");
        if (!string.IsNullOrEmpty(saCreate) && bool.TryParse(saCreate, out var createSa)) 
            opt.SuperAdmin.CreateIfNotExists = createSa;

        // ENV Secret
        var envSecret = config["AUTH_ENV_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_ENV_SECRET");
        if (!string.IsNullOrEmpty(envSecret)) opt.EnvSecret = envSecret;

        // Project ID
        var projectId = config["AUTH_PROJECT_ID"] ?? Environment.GetEnvironmentVariable("AUTH_PROJECT_ID");
        if (!string.IsNullOrEmpty(projectId)) opt.ProjectId = projectId;

        // Emergency Access
        var emergEnabled = config["AUTH_EMERGENCY_ACCESS_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_ENABLED");
        if (!string.IsNullOrEmpty(emergEnabled) && bool.TryParse(emergEnabled, out var eEnabled)) 
            opt.EmergencyAccess.Enabled = eEnabled;

        var emergKey = config["AUTH_EMERGENCY_ACCESS_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_EMERGENCY_ACCESS_KEY");
        if (!string.IsNullOrEmpty(emergKey)) opt.EmergencyAccess.Key = emergKey;

        // Password Policy
        if (int.TryParse(
            config["AUTH_PASSWORD_MIN_LENGTH"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_MIN_LENGTH"),
            out var minLen)) opt.Password.MinLength = minLen;

        var reqUpper = config["AUTH_PASSWORD_REQUIRE_UPPERCASE"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_UPPERCASE");
        if (!string.IsNullOrEmpty(reqUpper) && bool.TryParse(reqUpper, out var upper)) 
            opt.Password.RequireUppercase = upper;
            
        var reqLower = config["AUTH_PASSWORD_REQUIRE_LOWERCASE"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_LOWERCASE");
        if (!string.IsNullOrEmpty(reqLower) && bool.TryParse(reqLower, out var lower)) 
            opt.Password.RequireLowercase = lower;
            
        var reqDigit = config["AUTH_PASSWORD_REQUIRE_DIGIT"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_DIGIT");
        if (!string.IsNullOrEmpty(reqDigit) && bool.TryParse(reqDigit, out var digit)) 
            opt.Password.RequireDigit = digit;
            
        var reqSpecial = config["AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR");
        if (!string.IsNullOrEmpty(reqSpecial) && bool.TryParse(reqSpecial, out var special)) 
            opt.Password.RequireSpecialChar = special;

        var bcryptWork = config["AUTH_BCRYPT_WORK_FACTOR"] ?? Environment.GetEnvironmentVariable("AUTH_BCRYPT_WORK_FACTOR");
        if (!string.IsNullOrEmpty(bcryptWork) && int.TryParse(bcryptWork, out var work))
            opt.Password.BcryptWorkFactor = work;

        // Google OAuth
        var googleEnabled = config["AUTH_GOOGLE_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_ENABLED");
        if (!string.IsNullOrEmpty(googleEnabled) && bool.TryParse(googleEnabled, out var gEnabled)) 
            opt.Google.Enabled = gEnabled;

        var gClientId = config["AUTH_GOOGLE_CLIENT_ID"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_CLIENT_ID");
        if (!string.IsNullOrEmpty(gClientId)) opt.Google.ClientId = gClientId;

        var gClientSecret = config["AUTH_GOOGLE_CLIENT_SECRET"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_CLIENT_SECRET");
        if (!string.IsNullOrEmpty(gClientSecret)) opt.Google.ClientSecret = gClientSecret;

        var gRedirectUri = config["AUTH_GOOGLE_REDIRECT_URI"] ?? Environment.GetEnvironmentVariable("AUTH_GOOGLE_REDIRECT_URI");
        if (!string.IsNullOrEmpty(gRedirectUri)) opt.Google.RedirectUri = gRedirectUri;

        // Role Options
        var allowMultipleRoles = config["AUTH_ROLE_ALLOW_MULTIPLE"] ?? Environment.GetEnvironmentVariable("AUTH_ROLE_ALLOW_MULTIPLE");
        if (!string.IsNullOrEmpty(allowMultipleRoles) && bool.TryParse(allowMultipleRoles, out var allowMultiple))
            opt.Role.AllowMultipleRoles = allowMultiple;

        var enablePermissionCaching = config["AUTH_PERMISSION_CACHING_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_PERMISSION_CACHING_ENABLED");
        if (!string.IsNullOrEmpty(enablePermissionCaching) && bool.TryParse(enablePermissionCaching, out var cacheEnabled))
            opt.Role.EnablePermissionCaching = cacheEnabled;

        // Lockout Options
        if (int.TryParse(
            config["AUTH_LOCKOUT_MAX_ATTEMPTS"] ?? Environment.GetEnvironmentVariable("AUTH_LOCKOUT_MAX_ATTEMPTS"),
            out var maxAttempts)) opt.Lockout.MaxFailedAttempts = maxAttempts;

        if (int.TryParse(
            config["AUTH_LOCKOUT_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_LOCKOUT_MINUTES"),
            out var lockoutMins)) opt.Lockout.LockoutMinutes = lockoutMins;

        // Rate Limit Options
        var rlEnabled = config["AUTH_RATELIMIT_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_ENABLED");
        if (!string.IsNullOrEmpty(rlEnabled) && bool.TryParse(rlEnabled, out var rlEnabledVal))
            opt.RateLimit.EnableRateLimiting = rlEnabledVal;

        if (int.TryParse(
            config["AUTH_RATELIMIT_PERMIT_LIMIT"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_PERMIT_LIMIT"),
            out var permitLimit)) opt.RateLimit.PermitLimit = permitLimit;

        if (int.TryParse(
            config["AUTH_RATELIMIT_WINDOW_SECONDS"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_WINDOW_SECONDS"),
            out var windowSecs)) opt.RateLimit.WindowSeconds = windowSecs;

        if (int.TryParse(
            config["AUTH_RATELIMIT_QUEUE_LIMIT"] ?? Environment.GetEnvironmentVariable("AUTH_RATELIMIT_QUEUE_LIMIT"),
            out var queueLim)) opt.RateLimit.QueueLimit = queueLim;

        // Security Headers Options
        var shEnabled = config["AUTH_SECURITY_HEADERS_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_SECURITY_HEADERS_ENABLED");
        if (!string.IsNullOrEmpty(shEnabled) && bool.TryParse(shEnabled, out var shEnabledVal))
            opt.SecurityHeaders.Enable = shEnabledVal;

        var csp = config["AUTH_SECURITY_HEADERS_CSP"] ?? Environment.GetEnvironmentVariable("AUTH_SECURITY_HEADERS_CSP");
        if (!string.IsNullOrEmpty(csp)) opt.SecurityHeaders.ContentSecurityPolicy = csp;

        // Frontend URL
        var fUrl = config["AUTH_FRONTEND_URL"] ?? Environment.GetEnvironmentVariable("AUTH_FRONTEND_URL");
        if (!string.IsNullOrEmpty(fUrl)) opt.FrontendUrl = fUrl;

        // Register configuration
        var regAllowAnonymous = config["AUTH_REGISTER_ALLOW_ANONYMOUS"] ?? Environment.GetEnvironmentVariable("AUTH_REGISTER_ALLOW_ANONYMOUS");
        if (!string.IsNullOrEmpty(regAllowAnonymous) && bool.TryParse(regAllowAnonymous, out var allowAnonymous))
            opt.Register.AllowAnonymous = allowAnonymous;

        // Password Reset / Mail providers
        var pwResetEnabled = config["AUTH_PASSWORD_RESET_ENABLED"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_RESET_ENABLED");
        if (!string.IsNullOrEmpty(pwResetEnabled) && bool.TryParse(pwResetEnabled, out var pwResetEnabledVal))
            opt.PasswordReset.Enabled = pwResetEnabledVal;

        var mailProvider = config["AUTH_MAIL_PROVIDER"] ?? Environment.GetEnvironmentVariable("AUTH_MAIL_PROVIDER");
        if (!string.IsNullOrEmpty(mailProvider)) opt.PasswordReset.MailProvider = mailProvider;

        var brevoApiKey = config["AUTH_BREVO_API_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_BREVO_API_KEY");
        if (!string.IsNullOrEmpty(brevoApiKey)) opt.PasswordReset.BrevoApiKey = brevoApiKey;

        // Password Reset / Mailgun options
        if (int.TryParse(
            config["AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES"] ?? Environment.GetEnvironmentVariable("AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES"),
            out var otpExp)) opt.PasswordReset.OtpExpiryMinutes = otpExp;

        var mgDomain = config["AUTH_MAILGUN_DOMAIN"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_DOMAIN");
        if (!string.IsNullOrEmpty(mgDomain)) opt.PasswordReset.MailgunDomain = mgDomain;

        var mgKey = config["AUTH_MAILGUN_API_KEY"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_API_KEY");
        if (!string.IsNullOrEmpty(mgKey)) opt.PasswordReset.MailgunApiKey = mgKey;

        var mgFrom = config["AUTH_MAILGUN_FROM"] ?? Environment.GetEnvironmentVariable("AUTH_MAILGUN_FROM");
        if (!string.IsNullOrEmpty(mgFrom)) opt.PasswordReset.FromAddress = mgFrom;

        // SMTP
        var smtpHost = config["AUTH_SMTP_HOST"] ?? Environment.GetEnvironmentVariable("AUTH_SMTP_HOST");
        if (!string.IsNullOrEmpty(smtpHost)) opt.PasswordReset.Smtp.Host = smtpHost;

        if (int.TryParse(
            config["AUTH_SMTP_PORT"] ?? Environment.GetEnvironmentVariable("AUTH_SMTP_PORT"),
            out var smtpPort)) opt.PasswordReset.Smtp.Port = smtpPort;

        var smtpUser = config["AUTH_SMTP_USER"] ?? Environment.GetEnvironmentVariable("AUTH_SMTP_USER");
        if (!string.IsNullOrEmpty(smtpUser)) opt.PasswordReset.Smtp.Username = smtpUser;

        var smtpPass = config["AUTH_SMTP_PASSWORD"] ?? Environment.GetEnvironmentVariable("AUTH_SMTP_PASSWORD");
        if (!string.IsNullOrEmpty(smtpPass)) opt.PasswordReset.Smtp.Password = smtpPass;

        var smtpSsl = config["AUTH_SMTP_USE_SSL"] ?? Environment.GetEnvironmentVariable("AUTH_SMTP_USE_SSL");
        if (!string.IsNullOrEmpty(smtpSsl) && bool.TryParse(smtpSsl, out var useSsl))
            opt.PasswordReset.Smtp.UseSsl = useSsl;

        // CORS Options
        var corsOrigins = config["AUTH_CORS_ALLOWED_ORIGINS"] ?? Environment.GetEnvironmentVariable("AUTH_CORS_ALLOWED_ORIGINS");
        if (!string.IsNullOrEmpty(corsOrigins))
        {
            opt.Cors.AllowedOrigins = corsOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        else if (!string.IsNullOrEmpty(opt.FrontendUrl))
        {
            opt.Cors.AllowedOrigins = new List<string> { opt.FrontendUrl };
        }

        var corsAllowAny = config["AUTH_CORS_ALLOW_ANY_ORIGIN"] ?? Environment.GetEnvironmentVariable("AUTH_CORS_ALLOW_ANY_ORIGIN");
        if (!string.IsNullOrEmpty(corsAllowAny) && bool.TryParse(corsAllowAny, out var anyOrig))
            opt.Cors.AllowAnyOrigin = anyOrig;

        // Cookie Options
        var cookieName = config["AUTH_COOKIE_NAME"] ?? Environment.GetEnvironmentVariable("AUTH_COOKIE_NAME");
        if (!string.IsNullOrEmpty(cookieName)) opt.Cookie.CookieName = cookieName;

        var cookieHttpOnly = config["AUTH_COOKIE_HTTP_ONLY"] ?? Environment.GetEnvironmentVariable("AUTH_COOKIE_HTTP_ONLY");
        if (!string.IsNullOrEmpty(cookieHttpOnly) && bool.TryParse(cookieHttpOnly, out var httpOnly))
            opt.Cookie.HttpOnly = httpOnly;

        var cookieSecure = config["AUTH_COOKIE_SECURE"] ?? Environment.GetEnvironmentVariable("AUTH_COOKIE_SECURE");
        if (!string.IsNullOrEmpty(cookieSecure) && bool.TryParse(cookieSecure, out var secure))
            opt.Cookie.Secure = secure;

        var cookieSameSite = config["AUTH_COOKIE_SAME_SITE"] ?? Environment.GetEnvironmentVariable("AUTH_COOKIE_SAME_SITE");
        if (!string.IsNullOrEmpty(cookieSameSite))
        {
            opt.Cookie.SameSite = cookieSameSite;
        }
        else
        {
            var env = config["ASPNETCORE_ENVIRONMENT"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                      ?? config["DOTNET_ENVIRONMENT"] ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

            opt.Cookie.SameSite = string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase)
                ? "Lax"
                : "None";
        }
    }

    public JwtOptions Jwt { get; set; } = new();
    public RefreshTokenOptions RefreshToken { get; set; } = new();
    public RegisterOptions Register { get; set; } = new();
    public LockoutOptions Lockout { get; set; } = new();
    public AuditOptions Audit { get; set; } = new();
    public AuthCookieOptions Cookie { get; set; } = new();
    public PasswordOptions Password { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();
    public SuperAdminOptions SuperAdmin { get; set; } = new();
    public EmergencyAccessOptions EmergencyAccess { get; set; } = new();
    public DatabaseOptions Database { get; set; } = new();
    public GoogleOAuthOptions Google { get; set; } = new();
    public RoleOptions Role { get; set; } = new();
    public SecurityHeadersOptions SecurityHeaders { get; set; } = new();
    public PasswordResetOptions PasswordReset { get; set; } = new();
    public CorsOptions Cors { get; set; } = new();

    /// <summary>
    /// Unique project identifier embedded in every JWT.
    /// Set via AUTH_PROJECT_ID environment variable.
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Secret used to verify ENV authenticity (AUTH_ENV_SECRET).
    /// </summary>
    public string EnvSecret { get; set; } = string.Empty;

    /// <summary>
    /// Base URL of the frontend application for redirection.
    /// Set via AUTH_FRONTEND_URL environment variable.
    /// </summary>
    public string FrontendUrl { get; set; } = string.Empty;
}

public class DatabaseOptions
{
    /// <summary>
    /// postgres | mssql — set via AUTH_DB_PROVIDER
    /// </summary>
    public string Provider { get; set; } = "mssql";

    /// <summary>
    /// Full EF connection string — set via AUTH_DB_CONNECTION_STRING
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Assembly name for migrations — set via AUTH_DB_MIGRATIONS_ASSEMBLY
    /// </summary>
    public string? MigrationsAssembly { get; set; }
}

public class RateLimitOptions
{
    public bool EnableRateLimiting { get; set; } = true;
    public int PermitLimit { get; set; } = 10;
    public int WindowSeconds { get; set; } = 60;
    public int QueueLimit { get; set; } = 0;
}

public class JwtOptions
{
    /// <summary>AUTH_JWT_SECRET</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>AUTH_JWT_ISSUER</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>AUTH_JWT_AUDIENCE</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>AUTH_JWT_EXP_MINUTES</summary>
    public int ExpiryMinutes { get; set; } = 60;
}

public class RefreshTokenOptions
{
    /// <summary>AUTH_REFRESH_TOKEN_EXP_DAYS</summary>
    public int ExpiryDays { get; set; } = 7;
    public bool RotateTokens { get; set; } = true;

    /// <summary>AUTH_TOKEN_CLEANUP_INTERVAL_HOURS (default: 24)</summary>
    public int TokenCleanupIntervalHours { get; set; } = 24;
}

public class LockoutOptions
{
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}

public class AuditOptions
{
    public bool EnableAuditLogging { get; set; } = true;
}

public class AuthCookieOptions
{
    public bool UseCookies { get; set; } = true;
    public string CookieName { get; set; } = "auth_refresh";
    public bool HttpOnly { get; set; } = true;
    public bool Secure { get; set; } = true;
    public string SameSite { get; set; } = "Strict";
}

public class PasswordOptions
{
    public int MinLength { get; set; } = 8;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public int BcryptWorkFactor { get; set; } = 11;
    public bool RequireDigit { get; set; } = true;
    public bool RequireSpecialChar { get; set; } = false;
}

public class SuperAdminOptions
{
    /// <summary>AUTH_SUPERADMIN_USERNAME</summary>
    public string? Username { get; set; } = "zhmdff";

    /// <summary>AUTH_SUPERADMIN_EMAIL</summary>
    public string? Email { get; set; } = "zhmdff@gmail.com";

    /// <summary>AUTH_SUPERADMIN_PHONE</summary>
    public string? Phone { get; set; } = "+994514771559";

    /// <summary>AUTH_SUPERADMIN_PASSWORD (plain, hashed internally)</summary>
    public string? Password { get; set; } = "zHmdff09!";

    /// <summary>AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS</summary>
    public bool CreateIfNotExists { get; set; } = true;

    public const string RoleName = "SuperAdmin";
}

public class EmergencyAccessOptions
{
    /// <summary>AUTH_EMERGENCY_ACCESS_ENABLED</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>AUTH_EMERGENCY_ACCESS_KEY</summary>
    public string? Key { get; set; }

    /// <summary>Token TTL in minutes (default: 5 minutes)</summary>
    public int TokenExpiryMinutes { get; set; } = 5;
}

public class GoogleOAuthOptions
{
    public bool Enabled { get; set; } = false;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string? RedirectUri { get; set; }
}

public class RoleOptions
{
    /// <summary>
    /// AUTH_ROLE_ALLOW_MULTIPLE
    /// If false (default), users can only have one role. Assigning a new role will remove existing ones.
    /// </summary>
    public bool AllowMultipleRoles { get; set; } = false;

    /// <summary>
    /// AUTH_PERMISSION_CACHING_ENABLED
    /// If true, user permissions and roles are cached in memory.
    /// </summary>
    public bool EnablePermissionCaching { get; set; } = false;
}

public class SecurityHeadersOptions
{
    /// <summary>
    /// When true (default), security headers are injected into every response by UseZhmdff.Auth.
    /// Set AUTH_SECURITY_HEADERS_ENABLED=false to disable.
    /// </summary>
    public bool Enable { get; set; } = true;

    /// <summary>
    /// Content-Security-Policy header value.
    /// Defaults to "default-src 'self'" — restrict to same origin only.
    /// Set AUTH_SECURITY_HEADERS_CSP to override.
    /// </summary>
    public string ContentSecurityPolicy { get; set; } = "default-src 'self'";
}

public class PasswordResetOptions
{
    /// <summary>
    /// Whether the forgot/reset password feature is enabled (default: true).
    /// Set via AUTH_PASSWORD_RESET_ENABLED.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Supported providers: "mailgun" or "brevo" (default: "mailgun").
    /// Set via AUTH_MAIL_PROVIDER.
    /// </summary>
    public string MailProvider { get; set; } = "mailgun";

    /// <summary>
    /// Brevo API key — set via AUTH_BREVO_API_KEY.
    /// </summary>
    public string BrevoApiKey { get; set; } = string.Empty;

    /// <summary>
    /// OTP validity window in minutes (default: 10).
    /// Set via AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES.
    /// </summary>
    public int OtpExpiryMinutes { get; set; } = 10;

    /// <summary>
    /// Mailgun sending domain — set via AUTH_MAILGUN_DOMAIN.
    /// </summary>
    public string MailgunDomain { get; set; } = string.Empty;

    /// <summary>
    /// Mailgun API key — set via AUTH_MAILGUN_API_KEY.
    /// </summary>
    public string MailgunApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Sender "From" address. Defaults to noreply@{MailgunDomain}.
    /// Set via AUTH_MAILGUN_FROM.
    /// </summary>
    public string? FromAddress { get; set; }

    /// <summary>
    /// SMTP settings — set via AUTH_SMTP_*
    /// </summary>
    public SmtpOptions Smtp { get; set; } = new();
}

public class SmtpOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool UseSsl { get; set; } = true;
}

public class RegisterOptions
{
    /// <summary>
    /// AUTH_REGISTER_ALLOW_ANONYMOUS
    /// If true (default), anyone can hit the /register endpoint.
    /// If false, only authenticated SuperAdmins can register new users.
    /// </summary>
    public bool AllowAnonymous { get; set; } = true;
}

public class CorsOptions
{
    /// <summary>
    /// AUTH_CORS_ALLOWED_ORIGINS
    /// Comma-separated list of allowed origins. 
    /// If empty but AUTH_FRONTEND_URL is set, uses FrontendUrl.
    /// </summary>
    public List<string> AllowedOrigins { get; set; } = new();

    /// <summary>
    /// AUTH_CORS_ALLOW_ANY_ORIGIN
    /// If true, translates to AllowAnyOrigin (DANGEROUS for prod).
    /// </summary>
    public bool AllowAnyOrigin { get; set; } = false;
}
