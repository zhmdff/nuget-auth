namespace AuthPackage.Core.Options;

public class AuthPackageOptions
{
    public JwtOptions Jwt { get; set; } = new();
    public RefreshTokenOptions RefreshToken { get; set; } = new();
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
    public string? Username { get; set; }

    /// <summary>AUTH_SUPERADMIN_EMAIL</summary>
    public string? Email { get; set; }

    /// <summary>AUTH_SUPERADMIN_PHONE</summary>
    public string? Phone { get; set; }

    /// <summary>AUTH_SUPERADMIN_PASSWORD (plain, hashed internally)</summary>
    public string? Password { get; set; }

    /// <summary>AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS</summary>
    public bool CreateIfNotExists { get; set; } = false;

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
}

public class RoleOptions
{
    /// <summary>
    /// AUTH_ROLE_ALLOW_MULTIPLE
    /// If false (default), users can only have one role. Assigning a new role will remove existing ones.
    /// </summary>
    public bool AllowMultipleRoles { get; set; } = false;
}

public class SecurityHeadersOptions
{
    /// <summary>
    /// When true (default), security headers are injected into every response by UseAuthPackage.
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
}
