using Microsoft.Extensions.Configuration;

namespace Zhmdff.Auth;

public enum AuthPreset
{
    /// <summary>Everyone can register and login.</summary>
    Public,
    /// <summary>Only SuperAdmin can register users. Everyone can login.</summary>
    Restricted,
    /// <summary>Strictly only SuperAdmin can login. Registration disabled.</summary>
    Solo
}

public enum RoleSeedPreset
{
    /// <summary>No roles are seeded automatically.</summary>
    None,
    /// <summary>Only the SuperAdmin role is seeded (default).</summary>
    OnlySuperAdmin,
    /// <summary>Seeds SuperAdmin, Admin, Moderator, and User roles.</summary>
    Full
}

public class AuthPackageOptions
{
    /// <summary>
    /// Binds configuration values from three sources with fallback priority:
    /// 1. Hierarchical appsettings.json (e.g. "Auth:Jwt:SecretKey")
    /// 2. Flat appsettings.json (e.g. "AUTH_JWT_SECRET")
    /// 3. Environment variables (e.g. AUTH_JWT_SECRET)
    /// This allows consumers to use whichever configuration style they prefer.
    /// </summary>
    private static string? Get(string key, IConfiguration config) =>
        config[key] ?? Environment.GetEnvironmentVariable(key);

    /// <summary>
    /// Reads a configuration value, preferring hierarchical key first, then flat key, then env var.
    /// Example: Get(config, "Auth:Jwt:SecretKey", "AUTH_JWT_SECRET")
    /// </summary>
    private static string? Get(IConfiguration config, string hierarchicalKey, string flatEnvKey) =>
        config[hierarchicalKey] ?? Get(flatEnvKey, config);
    public static void BindFromEnvironment(AuthPackageOptions opt, IConfiguration config)
    {
        // Preset
        var preset = Get(config, "Auth:Preset", "AUTH_PRESET");
        if (!string.IsNullOrEmpty(preset) && Enum.TryParse<AuthPreset>(preset, true, out var p))
            opt.Preset = p;

        // JWT
        var jwtSecret = Get(config, "Auth:Jwt:SecretKey", "AUTH_JWT_SECRET");
        if (!string.IsNullOrEmpty(jwtSecret)) opt.Jwt.SecretKey = jwtSecret;

        var jwtIssuer = Get(config, "Auth:Jwt:Issuer", "AUTH_JWT_ISSUER");
        if (!string.IsNullOrEmpty(jwtIssuer)) opt.Jwt.Issuer = jwtIssuer;

        var jwtAudience = Get(config, "Auth:Jwt:Audience", "AUTH_JWT_AUDIENCE");
        if (!string.IsNullOrEmpty(jwtAudience)) opt.Jwt.Audience = jwtAudience;

        if (int.TryParse(
        Get(config, "Auth:Jwt:ExpiryMinutes", "AUTH_JWT_EXP_MINUTES"),
        out var jwtExp)) opt.Jwt.ExpiryMinutes = jwtExp;

        // Refresh Token
        if (int.TryParse(
        Get(config, "Auth:RefreshToken:ExpiryDays", "AUTH_REFRESH_TOKEN_EXP_DAYS"),
        out var rtDays)) opt.RefreshToken.ExpiryDays = rtDays;

        if (int.TryParse(
        Get(config, "Auth:RefreshToken:TokenCleanupIntervalHours", "AUTH_TOKEN_CLEANUP_INTERVAL_HOURS"),
        out var cleanupHours)) opt.RefreshToken.TokenCleanupIntervalHours = cleanupHours;

        if (int.TryParse(
        Get(config, "Auth:RefreshToken:ReuseGraceSeconds", "AUTH_REFRESH_TOKEN_REUSE_GRACE_SECONDS"),
        out var reuseGrace)) opt.RefreshToken.ReuseGraceSeconds = reuseGrace;

        // Device Trust
        var deviceTrustEnabled = Get(config, "Auth:DeviceTrust:Enabled", "AUTH_DEVICE_TRUST_ENABLED");
        if (!string.IsNullOrEmpty(deviceTrustEnabled) && bool.TryParse(deviceTrustEnabled, out var dtEnabled))
            opt.DeviceTrust.Enabled = dtEnabled;

        if (int.TryParse(
        Get(config, "Auth:DeviceTrust:ExpiryDays", "AUTH_DEVICE_TRUST_EXPIRY_DAYS"),
        out var dtExpiryDays)) opt.DeviceTrust.ExpiryDays = dtExpiryDays;

        // Database
        var dbProvider = Get(config, "Auth:Database:Provider", "AUTH_DB_PROVIDER");
        if (!string.IsNullOrEmpty(dbProvider)) opt.Database.Provider = dbProvider;

        var dbConnStr = Get(config, "Auth:Database:ConnectionString", "AUTH_DB_CONNECTION_STRING");
        if (!string.IsNullOrEmpty(dbConnStr)) opt.Database.ConnectionString = dbConnStr;

        var dbMigAsm = Get(config, "Auth:Database:MigrationsAssembly", "AUTH_DB_MIGRATIONS_ASSEMBLY");
        if (!string.IsNullOrEmpty(dbMigAsm)) opt.Database.MigrationsAssembly = dbMigAsm;

        var dbExcludeSoftDeleted = Get(config, "Auth:Database:ExcludeSoftDeletedFromUniqueIndexes", "AUTH_DB_EXCLUDE_SOFT_DELETED_UNIQUE");
        if (!string.IsNullOrEmpty(dbExcludeSoftDeleted) && bool.TryParse(dbExcludeSoftDeleted, out var excludeSoftDeleted))
            opt.Database.ExcludeSoftDeletedFromUniqueIndexes = excludeSoftDeleted;

        // SuperAdmin
        var saUser = Get(config, "Auth:SuperAdmin:Username", "AUTH_SUPERADMIN_USERNAME");
        if (!string.IsNullOrEmpty(saUser)) opt.SuperAdmin.Username = saUser;

        var saEmail = Get(config, "Auth:SuperAdmin:Email", "AUTH_SUPERADMIN_EMAIL");
        if (!string.IsNullOrEmpty(saEmail)) opt.SuperAdmin.Email = saEmail;

        var saPhone = Get(config, "Auth:SuperAdmin:Phone", "AUTH_SUPERADMIN_PHONE");
        if (!string.IsNullOrEmpty(saPhone)) opt.SuperAdmin.Phone = saPhone;

        var saPass = Get(config, "Auth:SuperAdmin:Password", "AUTH_SUPERADMIN_PASSWORD");
        if (!string.IsNullOrEmpty(saPass)) opt.SuperAdmin.Password = saPass;

        var saCreate = Get(config, "Auth:SuperAdmin:CreateIfNotExists", "AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS");
        if (!string.IsNullOrEmpty(saCreate) && bool.TryParse(saCreate, out var createSa))
            opt.SuperAdmin.CreateIfNotExists = createSa;

        var saSeedPreset = Get(config, "Auth:SuperAdmin:SeedPreset", "AUTH_SUPERADMIN_SEED_PRESET");
        if (!string.IsNullOrEmpty(saSeedPreset) && Enum.TryParse<RoleSeedPreset>(saSeedPreset, true, out var seedPreset))
            opt.SuperAdmin.SeedPreset = seedPreset;

        // ENV Secret
        var envSecret = Get(config, "Auth:EnvSecret", "AUTH_ENV_SECRET");
        if (!string.IsNullOrEmpty(envSecret)) opt.EnvSecret = envSecret;

        // Project ID
        var projectId = Get(config, "Auth:ProjectId", "AUTH_PROJECT_ID");
        if (!string.IsNullOrEmpty(projectId)) opt.ProjectId = projectId;

        // Emergency Access
        var emergEnabled = Get(config, "Auth:EmergencyAccess:Enabled", "AUTH_EMERGENCY_ACCESS_ENABLED");
        if (!string.IsNullOrEmpty(emergEnabled) && bool.TryParse(emergEnabled, out var eEnabled))
            opt.EmergencyAccess.Enabled = eEnabled;

        var emergKey = Get(config, "Auth:EmergencyAccess:Key", "AUTH_EMERGENCY_ACCESS_KEY");
        if (!string.IsNullOrEmpty(emergKey))
        {
            opt.EmergencyAccess.Key = emergKey;
            var keyBytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(emergKey));
            opt.EmergencyAccess.KeyHash = Convert.ToBase64String(keyBytes);
        }

        var emergKeyHash = Get(config, "Auth:EmergencyAccess:KeyHash", "AUTH_EMERGENCY_ACCESS_KEY_HASH");
        if (!string.IsNullOrEmpty(emergKeyHash)) opt.EmergencyAccess.KeyHash = emergKeyHash;

        var emergIps = Get(config, "Auth:EmergencyAccess:AllowedIps", "AUTH_EMERGENCY_ACCESS_ALLOWED_IPS");
        if (!string.IsNullOrEmpty(emergIps))
        {
            opt.EmergencyAccess.AllowedIps = emergIps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        // Password Policy
        if (int.TryParse(
        Get(config, "Auth:Password:MinLength", "AUTH_PASSWORD_MIN_LENGTH"),
        out var minLen)) opt.Password.MinLength = minLen;

        var reqUpper = Get(config, "Auth:Password:RequireUppercase", "AUTH_PASSWORD_REQUIRE_UPPERCASE");
        if (!string.IsNullOrEmpty(reqUpper) && bool.TryParse(reqUpper, out var upper))
            opt.Password.RequireUppercase = upper;

        var reqLower = Get(config, "Auth:Password:RequireLowercase", "AUTH_PASSWORD_REQUIRE_LOWERCASE");
        if (!string.IsNullOrEmpty(reqLower) && bool.TryParse(reqLower, out var lower))
            opt.Password.RequireLowercase = lower;

        var reqDigit = Get(config, "Auth:Password:RequireDigit", "AUTH_PASSWORD_REQUIRE_DIGIT");
        if (!string.IsNullOrEmpty(reqDigit) && bool.TryParse(reqDigit, out var digit))
            opt.Password.RequireDigit = digit;

        var reqSpecial = Get(config, "Auth:Password:RequireSpecialChar", "AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR");
        if (!string.IsNullOrEmpty(reqSpecial) && bool.TryParse(reqSpecial, out var special))
            opt.Password.RequireSpecialChar = special;

        var bcryptWork = Get(config, "Auth:Password:BcryptWorkFactor", "AUTH_BCRYPT_WORK_FACTOR");
        if (!string.IsNullOrEmpty(bcryptWork) && int.TryParse(bcryptWork, out var work))
            opt.Password.BcryptWorkFactor = work;

        var revokeOnChange = Get(config, "Auth:Password:RevokeSessionsOnChange", "AUTH_PASSWORD_REVOKE_SESSIONS_ON_CHANGE");
        if (!string.IsNullOrEmpty(revokeOnChange) && bool.TryParse(revokeOnChange, out var revoke))
            opt.Password.RevokeSessionsOnChange = revoke;

        // OAuth Master Toggle
        var oauthEnabled = Get(config, "Auth:OAuth:Enabled", "AUTH_OAUTH_ENABLED");
        if (!string.IsNullOrEmpty(oauthEnabled) && bool.TryParse(oauthEnabled, out var oaEnabled))
            opt.OAuth.Enabled = oaEnabled;

        var replaceUnconfirmed = Get(config, "Auth:OAuth:ReplaceUnconfirmedAccounts", "AUTH_OAUTH_REPLACE_UNCONFIRMED");
        if (!string.IsNullOrEmpty(replaceUnconfirmed) && bool.TryParse(replaceUnconfirmed, out var replaceUnconfirmedVal))
            opt.OAuth.ReplaceUnconfirmedAccounts = replaceUnconfirmedVal;

        // Google OAuth
        var googleEnabled = Get(config, "Auth:OAuth:Google:Enabled", "AUTH_GOOGLE_ENABLED");
        if (!string.IsNullOrEmpty(googleEnabled) && bool.TryParse(googleEnabled, out var gEnabled))
            opt.OAuth.Google.Enabled = gEnabled;

        var gClientId = Get(config, "Auth:OAuth:Google:ClientId", "AUTH_GOOGLE_CLIENT_ID");
        if (!string.IsNullOrEmpty(gClientId)) opt.OAuth.Google.ClientId = gClientId;

        var gClientSecret = Get(config, "Auth:OAuth:Google:ClientSecret", "AUTH_GOOGLE_CLIENT_SECRET");
        if (!string.IsNullOrEmpty(gClientSecret)) opt.OAuth.Google.ClientSecret = gClientSecret;

        var gRedirectUri = Get(config, "Auth:OAuth:Google:RedirectUri", "AUTH_GOOGLE_REDIRECT_URI");
        if (!string.IsNullOrEmpty(gRedirectUri)) opt.OAuth.Google.RedirectUri = gRedirectUri;

        var gAudiences = Get(config, "Auth:OAuth:Google:AllowedAudiences", "AUTH_GOOGLE_ALLOWED_AUDIENCES");
        if (!string.IsNullOrEmpty(gAudiences))
            opt.OAuth.Google.AllowedAudiences = gAudiences.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        // GitHub OAuth
        var githubEnabled = Get(config, "Auth:OAuth:GitHub:Enabled", "AUTH_GITHUB_ENABLED");
        if (!string.IsNullOrEmpty(githubEnabled) && bool.TryParse(githubEnabled, out var ghEnabled))
            opt.OAuth.GitHub.Enabled = ghEnabled;

        var ghClientId = Get(config, "Auth:OAuth:GitHub:ClientId", "AUTH_GITHUB_CLIENT_ID");
        if (!string.IsNullOrEmpty(ghClientId)) opt.OAuth.GitHub.ClientId = ghClientId;

        var ghClientSecret = Get(config, "Auth:OAuth:GitHub:ClientSecret", "AUTH_GITHUB_CLIENT_SECRET");
        if (!string.IsNullOrEmpty(ghClientSecret)) opt.OAuth.GitHub.ClientSecret = ghClientSecret;

        var ghRedirectUri = Get(config, "Auth:OAuth:GitHub:RedirectUri", "AUTH_GITHUB_REDIRECT_URI");
        if (!string.IsNullOrEmpty(ghRedirectUri)) opt.OAuth.GitHub.RedirectUri = ghRedirectUri;

        // Facebook OAuth
        var facebookEnabled = Get(config, "Auth:OAuth:Facebook:Enabled", "AUTH_FACEBOOK_ENABLED");
        if (!string.IsNullOrEmpty(facebookEnabled) && bool.TryParse(facebookEnabled, out var fbEnabled))
            opt.OAuth.Facebook.Enabled = fbEnabled;

        var fbClientId = Get(config, "Auth:OAuth:Facebook:ClientId", "AUTH_FACEBOOK_CLIENT_ID");
        if (!string.IsNullOrEmpty(fbClientId)) opt.OAuth.Facebook.ClientId = fbClientId;

        var fbClientSecret = Get(config, "Auth:OAuth:Facebook:ClientSecret", "AUTH_FACEBOOK_CLIENT_SECRET");
        if (!string.IsNullOrEmpty(fbClientSecret)) opt.OAuth.Facebook.ClientSecret = fbClientSecret;

        var fbRedirectUri = Get(config, "Auth:OAuth:Facebook:RedirectUri", "AUTH_FACEBOOK_REDIRECT_URI");
        if (!string.IsNullOrEmpty(fbRedirectUri)) opt.OAuth.Facebook.RedirectUri = fbRedirectUri;

        // Apple OAuth
        var appleEnabled = Get(config, "Auth:OAuth:Apple:Enabled", "AUTH_APPLE_ENABLED");
        if (!string.IsNullOrEmpty(appleEnabled) && bool.TryParse(appleEnabled, out var aEnabled))
            opt.OAuth.Apple.Enabled = aEnabled;

        var aClientId = Get(config, "Auth:OAuth:Apple:ClientId", "AUTH_APPLE_CLIENT_ID");
        if (!string.IsNullOrEmpty(aClientId)) opt.OAuth.Apple.ClientId = aClientId;

        var aTeamId = Get(config, "Auth:OAuth:Apple:TeamId", "AUTH_APPLE_TEAM_ID");
        if (!string.IsNullOrEmpty(aTeamId)) opt.OAuth.Apple.TeamId = aTeamId;

        var aKeyId = Get(config, "Auth:OAuth:Apple:KeyId", "AUTH_APPLE_KEY_ID");
        if (!string.IsNullOrEmpty(aKeyId)) opt.OAuth.Apple.KeyId = aKeyId;

        var aPrivateKey = Get(config, "Auth:OAuth:Apple:PrivateKey", "AUTH_APPLE_PRIVATE_KEY");
        if (!string.IsNullOrEmpty(aPrivateKey)) opt.OAuth.Apple.PrivateKey = aPrivateKey;

        var aRedirectUri = Get(config, "Auth:OAuth:Apple:RedirectUri", "AUTH_APPLE_REDIRECT_URI");
        if (!string.IsNullOrEmpty(aRedirectUri)) opt.OAuth.Apple.RedirectUri = aRedirectUri;

        var aNativeClientId = Get(config, "Auth:OAuth:Apple:NativeClientId", "AUTH_APPLE_NATIVE_CLIENT_ID");
        if (!string.IsNullOrEmpty(aNativeClientId)) opt.OAuth.Apple.NativeClientId = aNativeClientId;

        var tokenKey = Get(config, "Auth:OAuth:TokenEncryptionKey", "AUTH_TOKEN_ENCRYPTION_KEY");
        if (!string.IsNullOrEmpty(tokenKey)) opt.OAuth.TokenEncryptionKey = tokenKey;

        // Role Options
        var allowMultipleRoles = Get(config, "Auth:Role:AllowMultipleRoles", "AUTH_ROLE_ALLOW_MULTIPLE");
        if (!string.IsNullOrEmpty(allowMultipleRoles) && bool.TryParse(allowMultipleRoles, out var allowMultiple))
            opt.Role.AllowMultipleRoles = allowMultiple;

        var enablePermissionCaching = Get(config, "Auth:Role:EnablePermissionCaching", "AUTH_PERMISSION_CACHING_ENABLED");
        if (!string.IsNullOrEmpty(enablePermissionCaching) && bool.TryParse(enablePermissionCaching, out var cacheEnabled))
            opt.Role.EnablePermissionCaching = cacheEnabled;

        if (int.TryParse(
            Get(config, "Auth:Role:PermissionCacheMinutes", "AUTH_PERMISSION_CACHE_MINUTES"),
            out var cacheMins)) opt.Role.PermissionCacheMinutes = cacheMins;

        // Lockout Options
        if (int.TryParse(
        Get(config, "Auth:Lockout:MaxFailedAttempts", "AUTH_LOCKOUT_MAX_ATTEMPTS"),
        out var maxAttempts)) opt.Lockout.MaxFailedAttempts = maxAttempts;

        if (int.TryParse(
        Get(config, "Auth:Lockout:LockoutMinutes", "AUTH_LOCKOUT_MINUTES"),
        out var lockoutMins)) opt.Lockout.LockoutMinutes = lockoutMins;

        // Rate Limit Options
        var rlEnabled = Get(config, "Auth:RateLimit:EnableRateLimiting", "AUTH_RATELIMIT_ENABLED");
        if (!string.IsNullOrEmpty(rlEnabled) && bool.TryParse(rlEnabled, out var rlEnabledVal))
            opt.RateLimit.EnableRateLimiting = rlEnabledVal;

        if (int.TryParse(
        Get(config, "Auth:RateLimit:PermitLimit", "AUTH_RATELIMIT_PERMIT_LIMIT"),
        out var permitLimit)) opt.RateLimit.PermitLimit = permitLimit;

        if (int.TryParse(
        Get(config, "Auth:RateLimit:WindowSeconds", "AUTH_RATELIMIT_WINDOW_SECONDS"),
        out var windowSecs)) opt.RateLimit.WindowSeconds = windowSecs;

        if (int.TryParse(
        Get(config, "Auth:RateLimit:QueueLimit", "AUTH_RATELIMIT_QUEUE_LIMIT"),
        out var queueLim)) opt.RateLimit.QueueLimit = queueLim;

        // Security Headers Options
        var shEnabled = Get(config, "Auth:SecurityHeaders:Enable", "AUTH_SECURITY_HEADERS_ENABLED");
        if (!string.IsNullOrEmpty(shEnabled) && bool.TryParse(shEnabled, out var shEnabledVal))
            opt.SecurityHeaders.Enable = shEnabledVal;

        var csp = Get(config, "Auth:SecurityHeaders:ContentSecurityPolicy", "AUTH_SECURITY_HEADERS_CSP");
        if (!string.IsNullOrEmpty(csp)) opt.SecurityHeaders.ContentSecurityPolicy = csp;

        // Frontend URL
        var fUrl = Get(config, "Auth:FrontendUrl", "AUTH_FRONTEND_URL");
        if (!string.IsNullOrEmpty(fUrl)) opt.FrontendUrl = fUrl;

        // Backend URL
        var bUrl = Get(config, "Auth:BackendUrl", "AUTH_BACKEND_URL");
        if (!string.IsNullOrEmpty(bUrl)) opt.BackendUrl = bUrl;

        // Register configuration
        var regAllowAnonymous = Get(config, "Auth:Register:AllowAnonymous", "AUTH_REGISTER_ALLOW_ANONYMOUS");
        if (!string.IsNullOrEmpty(regAllowAnonymous) && bool.TryParse(regAllowAnonymous, out var allowAnonymous))
            opt.Register.AllowAnonymous = allowAnonymous;

        var issueToken = Get(config, "Auth:Register:IssueTokenOnRegistration", "AUTH_REGISTER_ISSUE_TOKEN");
        if (!string.IsNullOrEmpty(issueToken) && bool.TryParse(issueToken, out var issueTokenVal))
            opt.Register.IssueTokenOnRegistration = issueTokenVal;

        // Password Reset / Mail providers
        var pwResetEnabled = Get(config, "Auth:PasswordReset:Enabled", "AUTH_PASSWORD_RESET_ENABLED");
        if (!string.IsNullOrEmpty(pwResetEnabled) && bool.TryParse(pwResetEnabled, out var pwResetEnabledVal))
            opt.PasswordReset.Enabled = pwResetEnabledVal;

        var emailConfirmEnabled = Get(config, "Auth:EmailConfirmation:Enabled", "AUTH_EMAIL_CONFIRMATION_ENABLED");
        if (!string.IsNullOrEmpty(emailConfirmEnabled) && bool.TryParse(emailConfirmEnabled, out var emailConfirmEnabledVal))
            opt.EmailConfirmation.Enabled = emailConfirmEnabledVal;

        if (int.TryParse(
            Get(config, "Auth:PasswordReset:ResendCooldownSeconds", "AUTH_PASSWORD_RESET_RESEND_COOLDOWN"),
            out var resendCooldown)) opt.PasswordReset.ResendCooldownSeconds = resendCooldown;

        var mailProvider = Get(config, "Auth:PasswordReset:MailProvider", "AUTH_MAIL_PROVIDER");
        if (!string.IsNullOrEmpty(mailProvider)) opt.PasswordReset.MailProvider = mailProvider;

        var brevoApiKey = Get(config, "Auth:PasswordReset:BrevoApiKey", "AUTH_BREVO_API_KEY");
        if (!string.IsNullOrEmpty(brevoApiKey)) opt.PasswordReset.BrevoApiKey = brevoApiKey;

        // Password Reset / Mailgun options
        if (int.TryParse(
        Get(config, "Auth:PasswordReset:OtpExpiryMinutes", "AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES"),
        out var otpExp)) opt.PasswordReset.OtpExpiryMinutes = otpExp;

        if (int.TryParse(
            Get(config, "Auth:PasswordReset:MaxOtpVerifyAttempts", "AUTH_PASSWORD_RESET_MAX_OTP_ATTEMPTS"),
            out var maxOtpAttempts)) opt.PasswordReset.MaxOtpVerifyAttempts = maxOtpAttempts;

        var mgDomain = Get(config, "Auth:PasswordReset:MailgunDomain", "AUTH_MAILGUN_DOMAIN");
        if (!string.IsNullOrEmpty(mgDomain)) opt.PasswordReset.MailgunDomain = mgDomain;

        var mgKey = Get(config, "Auth:PasswordReset:MailgunApiKey", "AUTH_MAILGUN_API_KEY");
        if (!string.IsNullOrEmpty(mgKey)) opt.PasswordReset.MailgunApiKey = mgKey;

        var mgFrom = Get(config, "Auth:PasswordReset:FromAddress", "AUTH_MAILGUN_FROM");
        if (!string.IsNullOrEmpty(mgFrom)) opt.PasswordReset.FromAddress = mgFrom;

        // SMTP
        var smtpHost = Get(config, "Auth:PasswordReset:Smtp:Host", "AUTH_SMTP_HOST");
        if (!string.IsNullOrEmpty(smtpHost)) opt.PasswordReset.Smtp.Host = smtpHost;

        if (int.TryParse(
        Get(config, "Auth:PasswordReset:Smtp:Port", "AUTH_SMTP_PORT"),
        out var smtpPort)) opt.PasswordReset.Smtp.Port = smtpPort;

        var smtpUser = Get(config, "Auth:PasswordReset:Smtp:Username", "AUTH_SMTP_USER");
        if (!string.IsNullOrEmpty(smtpUser)) opt.PasswordReset.Smtp.Username = smtpUser;

        var smtpPass = Get(config, "Auth:PasswordReset:Smtp:Password", "AUTH_SMTP_PASSWORD");
        if (!string.IsNullOrEmpty(smtpPass)) opt.PasswordReset.Smtp.Password = smtpPass;

        var smtpSsl = Get(config, "Auth:PasswordReset:Smtp:UseSsl", "AUTH_SMTP_USE_SSL");
        if (!string.IsNullOrEmpty(smtpSsl) && bool.TryParse(smtpSsl, out var useSsl))
            opt.PasswordReset.Smtp.UseSsl = useSsl;

        // CORS Options
        var corsPolicyName = Get(config, "Auth:Cors:PolicyName", "AUTH_CORS_POLICY_NAME");
        if (!string.IsNullOrEmpty(corsPolicyName))
            opt.Cors.PolicyName = corsPolicyName;

        var corsOrigins = Get(config, "Auth:Cors:AllowedOrigins", "AUTH_CORS_ALLOWED_ORIGINS");
        if (!string.IsNullOrEmpty(corsOrigins))
        {
            opt.Cors.AllowedOrigins = corsOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        else if (!string.IsNullOrEmpty(opt.FrontendUrl))
        {
            opt.Cors.AllowedOrigins = new List<string> { opt.FrontendUrl };
        }

        var corsAllowAny = Get(config, "Auth:Cors:AllowAnyOrigin", "AUTH_CORS_ALLOW_ANY_ORIGIN");
        if (!string.IsNullOrEmpty(corsAllowAny) && bool.TryParse(corsAllowAny, out var anyOrig))
            opt.Cors.AllowAnyOrigin = anyOrig;

        // Cookie Options
        var cookieName = Get(config, "Auth:Cookie:CookieName", "AUTH_COOKIE_NAME");
        if (!string.IsNullOrEmpty(cookieName)) opt.Cookie.CookieName = cookieName;

        var cookiePerOrigin = Get(config, "Auth:Cookie:PerOrigin", "AUTH_COOKIE_PER_ORIGIN");
        if (!string.IsNullOrEmpty(cookiePerOrigin) && bool.TryParse(cookiePerOrigin, out var perOrigin))
            opt.Cookie.PerOrigin = perOrigin;

        var cookieHttpOnly = Get(config, "Auth:Cookie:HttpOnly", "AUTH_COOKIE_HTTP_ONLY");
        if (!string.IsNullOrEmpty(cookieHttpOnly) && bool.TryParse(cookieHttpOnly, out var httpOnly))
            opt.Cookie.HttpOnly = httpOnly;

        var cookieSecure = Get(config, "Auth:Cookie:Secure", "AUTH_COOKIE_SECURE");
        if (!string.IsNullOrEmpty(cookieSecure) && bool.TryParse(cookieSecure, out var secure))
            opt.Cookie.Secure = secure;

        var cookieSameSite = Get(config, "Auth:Cookie:SameSite", "AUTH_COOKIE_SAME_SITE");
        if (!string.IsNullOrEmpty(cookieSameSite))
        {
            opt.Cookie.SameSite = cookieSameSite;
        }
        else
        {
            var env = Get("ASPNETCORE_ENVIRONMENT", config);
            opt.Cookie.SameSite = (env == "Production") ? "None" : "Lax";
        }

        // Audit batch logging options
        var auditBatch = Get(config, "Auth:Audit:EnableBatchLogging", "AUTH_AUDIT_BATCH_LOGGING");
        if (!string.IsNullOrEmpty(auditBatch) && bool.TryParse(auditBatch, out var batchEnabled))
            opt.Audit.EnableBatchLogging = batchEnabled;

        if (int.TryParse(
            Get(config, "Auth:Audit:BatchSize", "AUTH_AUDIT_BATCH_SIZE"),
            out var batchSize)) opt.Audit.BatchSize = batchSize;

        if (int.TryParse(
            Get(config, "Auth:Audit:FlushIntervalSeconds", "AUTH_AUDIT_FLUSH_INTERVAL_SECONDS"),
            out var flushSecs)) opt.Audit.FlushIntervalSeconds = flushSecs;

        if (int.TryParse(
            Get(config, "Auth:Audit:RetentionDays", "AUTH_AUDIT_RETENTION_DAYS"),
            out var retentionDays)) opt.Audit.RetentionDays = retentionDays;

        if (bool.TryParse(
            Get(config, "Auth:Audit:LogTokenRefresh", "AUTH_AUDIT_LOG_TOKEN_REFRESH"),
            out var logTokenRefresh)) opt.Audit.LogTokenRefresh = logTokenRefresh;
    }
    public AuthPreset Preset { get; set; } = AuthPreset.Public;
    public JwtOptions Jwt { get; set; } = new();
    public RefreshTokenOptions RefreshToken { get; set; } = new();
    public DeviceTrustOptions DeviceTrust { get; set; } = new();
    public RegisterOptions Register { get; set; } = new();
    public LockoutOptions Lockout { get; set; } = new();
    public AuditOptions Audit { get; set; } = new();
    public AuthCookieOptions Cookie { get; set; } = new();
    public PasswordOptions Password { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();
    public SuperAdminOptions SuperAdmin { get; set; } = new();
    public EmergencyAccessOptions EmergencyAccess { get; set; } = new();
    public DatabaseOptions Database { get; set; } = new();
    public OAuthOptions OAuth { get; set; } = new();
    public RoleOptions Role { get; set; } = new();
    public SecurityHeadersOptions SecurityHeaders { get; set; } = new();
    public PasswordResetOptions PasswordReset { get; set; } = new();
    public EmailConfirmationOptions EmailConfirmation { get; set; } = new();
    public CorsOptions Cors { get; set; } = new();

    /// <summary>
    /// Convenience property to set the consumer's CORS policy name.
    /// Equivalent to <c>Cors.PolicyName</c>. Use whichever you prefer.
    /// Example: <c>opt.CorsPolicyName = "MyAppPolicy"</c>
    /// </summary>
    public string? CorsPolicyName
    {
        get => Cors.PolicyName;
        set => Cors.PolicyName = value;
    }

    /// <summary>
    /// Unique project identifier embedded in every JWT.
    /// Hierarchical key: <c>Auth:ProjectId</c> | Flat/env key: <c>AUTH_PROJECT_ID</c>
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Secret used to verify ENV authenticity.
    /// Hierarchical key: <c>Auth:EnvSecret</c> | Flat/env key: <c>AUTH_ENV_SECRET</c>
    /// </summary>
    public string EnvSecret { get; set; } = string.Empty;

    /// <summary>
    /// Base URL of the frontend application for redirection.
    /// Hierarchical key: <c>Auth:FrontendUrl</c> | Flat/env key: <c>AUTH_FRONTEND_URL</c>
    /// </summary>
    public string FrontendUrl { get; set; } = string.Empty;

    /// <summary>
    /// Base URL of the backend application. Used to construct OAuth callback URLs
    /// when <c>Auth:OAuth:Google:RedirectUri</c> is not explicitly set.
    /// Hierarchical key: <c>Auth:BackendUrl</c> | Flat/env key: <c>AUTH_BACKEND_URL</c>
    /// </summary>
    public string BackendUrl { get; set; } = string.Empty;
}

public class DatabaseOptions
{
    /// <summary>
    /// <c>postgres</c> | <c>mssql</c> | <c>sqlite</c>
    /// Hierarchical key: <c>Auth:Database:Provider</c> | Flat/env key: <c>AUTH_DB_PROVIDER</c>
    /// </summary>
    public string Provider { get; set; } = "mssql";

    /// <summary>
    /// Full EF connection string.
    /// Hierarchical key: <c>Auth:Database:ConnectionString</c> | Flat/env key: <c>AUTH_DB_CONNECTION_STRING</c>
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Assembly name for migrations.
    /// Hierarchical key: <c>Auth:Database:MigrationsAssembly</c> | Flat/env key: <c>AUTH_DB_MIGRATIONS_ASSEMBLY</c>
    /// </summary>
    public string? MigrationsAssembly { get; set; }

    /// <summary>
    /// When true (default), the unique indexes on NormalizedUserName/NormalizedEmail/NormalizedPhoneNumber
    /// only cover non-deleted rows, so a soft-deleted user's identifiers can be reused by a new/other user.
    /// Set false to keep identifiers permanently reserved even after soft delete.
    /// Hierarchical key: <c>Auth:Database:ExcludeSoftDeletedFromUniqueIndexes</c> | Flat/env key: <c>AUTH_DB_EXCLUDE_SOFT_DELETED_UNIQUE</c>
    /// </summary>
    public bool ExcludeSoftDeletedFromUniqueIndexes { get; set; } = true;
}

public class RateLimitOptions
{
    /// <summary>
    /// Applies ONLY to /auth endpoints (register, login, refresh, etc.).
    /// Does NOT affect /admin, /health, or any endpoints outside this package.
    /// Defaults to false — enable it here or use your own global rate limiting.
    /// Hierarchical key: <c>Auth:RateLimit:EnableRateLimiting</c> | Flat/env key: <c>AUTH_RATELIMIT_ENABLED</c>
    /// </summary>
    public bool EnableRateLimiting { get; set; } = false;

    /// <summary>Maximum requests allowed per window (default: 10).
    /// Hierarchical key: <c>Auth:RateLimit:PermitLimit</c> | Flat/env key: <c>AUTH_RATELIMIT_PERMIT_LIMIT</c></summary>
    public int PermitLimit { get; set; } = 10;

    /// <summary>Sliding window length in seconds (default: 60).
    /// Hierarchical key: <c>Auth:RateLimit:WindowSeconds</c> | Flat/env key: <c>AUTH_RATELIMIT_WINDOW_SECONDS</c></summary>
    public int WindowSeconds { get; set; } = 60;

    /// <summary>Number of requests to queue when the limit is reached before rejecting (default: 0 — reject immediately).
    /// Hierarchical key: <c>Auth:RateLimit:QueueLimit</c> | Flat/env key: <c>AUTH_RATELIMIT_QUEUE_LIMIT</c></summary>
    public int QueueLimit { get; set; } = 0;
}

public class JwtOptions
{
    /// <summary>
    /// Hierarchical key: <c>Auth:Jwt:SecretKey</c> | Flat/env key: <c>AUTH_JWT_SECRET</c>
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// Hierarchical key: <c>Auth:Jwt:Issuer</c> | Flat/env key: <c>AUTH_JWT_ISSUER</c>
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Hierarchical key: <c>Auth:Jwt:Audience</c> | Flat/env key: <c>AUTH_JWT_AUDIENCE</c>
    /// </summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Hierarchical key: <c>Auth:Jwt:ExpiryMinutes</c> | Flat/env key: <c>AUTH_JWT_EXP_MINUTES</c>
    /// </summary>
    public int ExpiryMinutes { get; set; } = 60;
}

public class RefreshTokenOptions
{
    /// <summary>
    /// Hierarchical key: <c>Auth:RefreshToken:ExpiryDays</c> | Flat/env key: <c>AUTH_REFRESH_TOKEN_EXP_DAYS</c>
    /// </summary>
    public int ExpiryDays { get; set; } = 7;

    /// <summary>When true (default), each use of a refresh token issues a new one and revokes the old one.
    /// Disabling this allows a single long-lived token but reduces security.</summary>
    public bool RotateTokens { get; set; } = true;

    /// <summary>
    /// Hierarchical key: <c>Auth:RefreshToken:TokenCleanupIntervalHours</c> | Flat/env key: <c>AUTH_TOKEN_CLEANUP_INTERVAL_HOURS</c>
    /// </summary>
    public int TokenCleanupIntervalHours { get; set; } = 24;

    /// <summary>Reusing a just-rotated-out refresh token within this many seconds of its
    /// rotation is tolerated as a benign duplicate/retry (e.g. a client that queued a
    /// refresh call while the server was briefly unreachable) instead of triggering
    /// theft-detection family revocation. Set to 0 to disable and restore strict
    /// single-use semantics.
    /// Hierarchical key: <c>Auth:RefreshToken:ReuseGraceSeconds</c> | Flat/env key: <c>AUTH_REFRESH_TOKEN_REUSE_GRACE_SECONDS</c>
    /// </summary>
    public int ReuseGraceSeconds { get; set; } = 15;
}

public class DeviceTrustOptions
{
    /// <summary>
    /// Enables the "remember this device" feature (a device trust token that survives normal
    /// logout, unlike the session refresh token). Default: false — opt-in per consumer.
    /// Hierarchical key: <c>Auth:DeviceTrust:Enabled</c> | Flat/env key: <c>AUTH_DEVICE_TRUST_ENABLED</c>
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Device trust token lifetime in days (default: 90).
    /// Hierarchical key: <c>Auth:DeviceTrust:ExpiryDays</c> | Flat/env key: <c>AUTH_DEVICE_TRUST_EXPIRY_DAYS</c>
    /// </summary>
    public int ExpiryDays { get; set; } = 90;
}

public record LockoutStep(int FailedAttempts, int LockoutMinutes);

public class LockoutOptions
{
    /// <summary>Number of consecutive failed logins before the account is locked (default: 10).
    /// Hierarchical key: <c>Auth:Lockout:MaxFailedAttempts</c> | Flat/env key: <c>AUTH_LOCKOUT_MAX_ATTEMPTS</c></summary>
    public int MaxFailedAttempts { get; set; } = 10;

    /// <summary>Flat lockout duration in minutes when progressive backoff is disabled (default: 15).
    /// Hierarchical key: <c>Auth:Lockout:LockoutMinutes</c> | Flat/env key: <c>AUTH_LOCKOUT_MINUTES</c></summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>
    /// When true, lockout duration escalates with repeated failures.
    /// Hierarchical key: <c>Auth:Lockout:EnableProgressiveBackoff</c>
    /// </summary>
    public bool EnableProgressiveBackoff { get; set; } = true;

    /// <summary>
    /// Ordered list of thresholds and their lockout durations.
    /// The highest matching step is applied.
    /// </summary>
    public List<LockoutStep> ProgressiveSteps { get; set; } = new()
    {
        new(5, 1),
        new(10, 15),
        new(20, 60)
    };
}

public class AuditOptions
{
    /// <summary>Master toggle for audit logging (default: true). When false, no audit entries are written regardless of other audit settings.</summary>
    public bool EnableAuditLogging { get; set; } = true;

    /// <summary>
    /// When true (default), audit entries are buffered in a Channel and flushed in batches.
    /// When false, entries are written to DB immediately on each call (original behavior).
    /// Hierarchical key: <c>Auth:Audit:EnableBatchLogging</c> | Flat/env key: <c>AUTH_AUDIT_BATCH_LOGGING</c>
    /// </summary>
    public bool EnableBatchLogging { get; set; } = true;

    /// <summary>
    /// Maximum audit entries per flush batch (default: 100).
    /// Hierarchical key: <c>Auth:Audit:BatchSize</c> | Flat/env key: <c>AUTH_AUDIT_BATCH_SIZE</c>
    /// </summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>
    /// Seconds to wait before flushing an incomplete batch (default: 5).
    /// Hierarchical key: <c>Auth:Audit:FlushIntervalSeconds</c> | Flat/env key: <c>AUTH_AUDIT_FLUSH_INTERVAL_SECONDS</c>
    /// </summary>
    public int FlushIntervalSeconds { get; set; } = 5;

    /// <summary>
    /// Audit entries older than this many days are deleted. 0 (default) keeps them forever.
    /// Hierarchical key: <c>Auth:Audit:RetentionDays</c> | Flat/env key: <c>AUTH_AUDIT_RETENTION_DAYS</c>
    /// </summary>
    public int RetentionDays { get; set; }

    /// <summary>
    /// When false, only failed token refreshes are logged. Every active user refreshes many times a day (default: true).
    /// Hierarchical key: <c>Auth:Audit:LogTokenRefresh</c> | Flat/env key: <c>AUTH_AUDIT_LOG_TOKEN_REFRESH</c>
    /// </summary>
    public bool LogTokenRefresh { get; set; } = true;
}

public class AuthCookieOptions
{
    /// <summary>When true (default), the refresh token is delivered in an HttpOnly cookie instead of the response body.
    /// Hierarchical key: <c>Auth:Cookie:UseCookies</c></summary>
    public bool UseCookies { get; set; } = true;

    /// <summary>Name of the refresh token cookie (default: <c>auth_refresh</c>).
    /// Hierarchical key: <c>Auth:Cookie:CookieName</c> | Flat/env key: <c>AUTH_COOKIE_NAME</c></summary>
    public string CookieName { get; set; } = "auth_refresh";

    /// <summary>When true, the cookie name is suffixed with the request <c>Origin</c> so apps on different origins sharing one API keep separate sessions (default: false).
    /// Hierarchical key: <c>Auth:Cookie:PerOrigin</c> | Flat/env key: <c>AUTH_COOKIE_PER_ORIGIN</c></summary>
    public bool PerOrigin { get; set; }

    /// <summary>Marks the cookie as HttpOnly, preventing JavaScript access (default: true). Keep true in production.
    /// Hierarchical key: <c>Auth:Cookie:HttpOnly</c> | Flat/env key: <c>AUTH_COOKIE_HTTP_ONLY</c></summary>
    public bool HttpOnly { get; set; } = true;

    /// <summary>Marks the cookie as Secure, transmitting only over HTTPS (default: true). Set false only for LAN HTTP deployments.
    /// Hierarchical key: <c>Auth:Cookie:Secure</c> | Flat/env key: <c>AUTH_COOKIE_SECURE</c></summary>
    public bool Secure { get; set; } = true;

    /// <summary>SameSite policy: <c>Lax</c>, <c>Strict</c>, or <c>None</c> (default: <c>Lax</c>; auto-set to <c>None</c> in Production).
    /// Hierarchical key: <c>Auth:Cookie:SameSite</c> | Flat/env key: <c>AUTH_COOKIE_SAME_SITE</c></summary>
    public string SameSite { get; set; } = "Lax";
}

public class PasswordOptions
{
    /// <summary>Minimum password length (default: 8).
    /// Hierarchical key: <c>Auth:Password:MinLength</c> | Flat/env key: <c>AUTH_PASSWORD_MIN_LENGTH</c></summary>
    public int MinLength { get; set; } = 8;

    /// <summary>Require at least one uppercase letter (default: false).
    /// Hierarchical key: <c>Auth:Password:RequireUppercase</c> | Flat/env key: <c>AUTH_PASSWORD_REQUIRE_UPPERCASE</c></summary>
    public bool RequireUppercase { get; set; } = false;

    /// <summary>Require at least one lowercase letter (default: false).
    /// Hierarchical key: <c>Auth:Password:RequireLowercase</c> | Flat/env key: <c>AUTH_PASSWORD_REQUIRE_LOWERCASE</c></summary>
    public bool RequireLowercase { get; set; } = false;

    /// <summary>BCrypt work factor controlling hash cost (default: 11). Higher = slower but more secure. Range: 10–14 recommended.
    /// Hierarchical key: <c>Auth:Password:BcryptWorkFactor</c> | Flat/env key: <c>AUTH_BCRYPT_WORK_FACTOR</c></summary>
    public int BcryptWorkFactor { get; set; } = 11;

    /// <summary>Require at least one digit (default: false).
    /// Hierarchical key: <c>Auth:Password:RequireDigit</c> | Flat/env key: <c>AUTH_PASSWORD_REQUIRE_DIGIT</c></summary>
    public bool RequireDigit { get; set; } = false;

    /// <summary>Require at least one special character (default: false).
    /// Hierarchical key: <c>Auth:Password:RequireSpecialChar</c> | Flat/env key: <c>AUTH_PASSWORD_REQUIRE_SPECIAL_CHAR</c></summary>
    public bool RequireSpecialChar { get; set; } = false;

    /// <summary>Number of previous passwords to remember and block reuse (default: 3). Set 0 to disable history checks.</summary>
    public int PasswordHistoryLimit { get; set; } = 3;

    /// <summary>Revoke all of the user's refresh tokens when they change their password (default: true), so other sessions can't keep renewing. Already-issued access tokens stay valid until they expire.
    /// Hierarchical key: <c>Auth:Password:RevokeSessionsOnChange</c> | Flat/env key: <c>AUTH_PASSWORD_REVOKE_SESSIONS_ON_CHANGE</c></summary>
    public bool RevokeSessionsOnChange { get; set; } = true;
}

public class SuperAdminOptions
{
    /// <summary>
    /// Hierarchical key: <c>Auth:SuperAdmin:Username</c> | Flat/env key: <c>AUTH_SUPERADMIN_USERNAME</c>
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// Hierarchical key: <c>Auth:SuperAdmin:Email</c> | Flat/env key: <c>AUTH_SUPERADMIN_EMAIL</c>
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Hierarchical key: <c>Auth:SuperAdmin:Phone</c> | Flat/env key: <c>AUTH_SUPERADMIN_PHONE</c>
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// Hierarchical key: <c>Auth:SuperAdmin:Password</c> | Flat/env key: <c>AUTH_SUPERADMIN_PASSWORD</c>
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// Hierarchical key: <c>Auth:SuperAdmin:CreateIfNotExists</c> | Flat/env key: <c>AUTH_SUPERADMIN_CREATE_IF_NOT_EXISTS</c>
    /// </summary>
    public bool CreateIfNotExists { get; set; } = true;

    /// <summary>
    /// Preset for seeding roles during SuperAdmin creation.
    /// Hierarchical key: <c>Auth:SuperAdmin:SeedPreset</c> | Flat/env key: <c>AUTH_SUPERADMIN_SEED_PRESET</c>
    /// </summary>
    public RoleSeedPreset SeedPreset { get; set; } = RoleSeedPreset.OnlySuperAdmin;

    public const string RoleName = "SuperAdmin";
}

public class EmergencyAccessOptions
{
    /// <summary>
    /// Hierarchical key: <c>Auth:EmergencyAccess:Enabled</c> | Flat/env key: <c>AUTH_EMERGENCY_ACCESS_ENABLED</c>
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Hierarchical key: <c>Auth:EmergencyAccess:Key</c> | Flat/env key: <c>AUTH_EMERGENCY_ACCESS_KEY</c>
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// Base64-encoded SHA-256 hash of the emergency access key.
    /// Set this directly instead of Key for extra security (Key is never stored).
    /// Auto-computed from Key if Key is set via BindFromEnvironment.
    /// </summary>
    public string? KeyHash { get; set; }

    /// <summary>Token TTL in minutes (default: 5 minutes)</summary>
    public int TokenExpiryMinutes { get; set; } = 5;

    /// <summary>Allowed requests per window (default: 3)</summary>
    public int PermitLimit { get; set; } = 3;

    /// <summary>Window length in seconds (default: 300)</summary>
    public int WindowSeconds { get; set; } = 300;

    /// <summary>
    /// Comma-delimited IP allow-list. Emergency endpoint rejects calls from IPs not listed.
    /// </summary>
    public List<string> AllowedIps { get; set; } = new();
}

public class OAuthOptions
{
    /// <summary>
    /// Master toggle for all social providers. If false, no social login routes are mapped.
    /// Hierarchical key: <c>Auth:OAuth:Enabled</c> | Flat/env key: <c>AUTH_OAUTH_ENABLED</c>
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// When true, a social login with a verified email takes over an existing account whose email was never confirmed:
    /// its password, sessions, 2FA, phone number and other social logins are removed. SuperAdmin accounts are never taken over.
    /// Keep false (default) unless your app confirms emails, otherwise real users lose their passwords.
    /// Hierarchical key: <c>Auth:OAuth:ReplaceUnconfirmedAccounts</c> | Flat/env key: <c>AUTH_OAUTH_REPLACE_UNCONFIRMED</c>
    /// </summary>
    public bool ReplaceUnconfirmedAccounts { get; set; } = false;

    /// <summary>
    /// 32 random bytes in base64. Encrypts the Apple refresh tokens kept for account deletion.
    /// Required with <see cref="AppleOAuthOptions.NativeClientId"/>. If it changes, stored tokens can no longer be revoked.
    /// Hierarchical key: <c>Auth:OAuth:TokenEncryptionKey</c> | Flat/env key: <c>AUTH_TOKEN_ENCRYPTION_KEY</c>
    /// </summary>
    public string? TokenEncryptionKey { get; set; }

    public GoogleOAuthOptions Google { get; set; } = new();
    public GitHubOAuthOptions GitHub { get; set; } = new();
    public FacebookOAuthOptions Facebook { get; set; } = new();
    public AppleOAuthOptions Apple { get; set; } = new();
    public OAuthCallbackPaths CallbackPaths { get; set; } = new();
}

public class GoogleOAuthOptions
{
    /// <summary>Enable Google OAuth login (default: false). Requires <c>Auth:OAuth:Enabled</c> to also be true.
    /// Flat/env key: <c>AUTH_GOOGLE_ENABLED</c></summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Google OAuth client ID from Google Cloud Console.
    /// Flat/env key: <c>AUTH_GOOGLE_CLIENT_ID</c></summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Google OAuth client secret.
    /// Flat/env key: <c>AUTH_GOOGLE_CLIENT_SECRET</c></summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>OAuth callback URL. Defaults to <c>{BackendUrl}/auth/google/callback</c> when not set.
    /// Flat/env key: <c>AUTH_GOOGLE_REDIRECT_URI</c></summary>
    public string? RedirectUri { get; set; }

    /// <summary>
    /// Client IDs (web, iOS, Android) whose ID tokens are accepted by <c>/auth/google/token</c>. Empty (default) turns phone login off.
    /// Flat/env key: <c>AUTH_GOOGLE_ALLOWED_AUDIENCES</c> (comma-separated)</summary>
    public List<string> AllowedAudiences { get; set; } = new();

    /// <summary>OAuth state token TTL in minutes (default: 5). State tokens prevent CSRF during the OAuth flow.</summary>
    public int StateExpiryMinutes { get; set; } = 5;
}

public class GitHubOAuthOptions
{
    /// <summary>Enable GitHub OAuth login (default: false). Requires <c>Auth:OAuth:Enabled</c> to also be true.
    /// Flat/env key: <c>AUTH_GITHUB_ENABLED</c></summary>
    public bool Enabled { get; set; } = false;

    /// <summary>GitHub OAuth App client ID.
    /// Flat/env key: <c>AUTH_GITHUB_CLIENT_ID</c></summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>GitHub OAuth App client secret.
    /// Flat/env key: <c>AUTH_GITHUB_CLIENT_SECRET</c></summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>OAuth callback URL. Defaults to <c>{BackendUrl}/auth/github/callback</c> when not set.
    /// Flat/env key: <c>AUTH_GITHUB_REDIRECT_URI</c></summary>
    public string? RedirectUri { get; set; }
}

public class FacebookOAuthOptions
{
    /// <summary>Enable Facebook OAuth login (default: false). Requires <c>Auth:OAuth:Enabled</c> to also be true.
    /// Flat/env key: <c>AUTH_FACEBOOK_ENABLED</c></summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Facebook App ID.
    /// Flat/env key: <c>AUTH_FACEBOOK_CLIENT_ID</c></summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Facebook App secret.
    /// Flat/env key: <c>AUTH_FACEBOOK_CLIENT_SECRET</c></summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>OAuth callback URL. Defaults to <c>{BackendUrl}/auth/facebook/callback</c> when not set.
    /// Flat/env key: <c>AUTH_FACEBOOK_REDIRECT_URI</c></summary>
    public string? RedirectUri { get; set; }
}

public class AppleOAuthOptions
{
    /// <summary>Enable Apple Sign In (default: false). Requires <c>Auth:OAuth:Enabled</c> to also be true.
    /// Flat/env key: <c>AUTH_APPLE_ENABLED</c></summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Apple Services ID (not the App ID).
    /// Flat/env key: <c>AUTH_APPLE_CLIENT_ID</c></summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>The iOS app's bundle ID. Setting it turns on <c>/auth/apple/token</c>; <see cref="ClientId"/> is only for the web.
    /// Flat/env key: <c>AUTH_APPLE_NATIVE_CLIENT_ID</c></summary>
    public string NativeClientId { get; set; } = string.Empty;

    /// <summary>Apple Developer Team ID (10-character string from the Apple Developer portal).
    /// Flat/env key: <c>AUTH_APPLE_TEAM_ID</c></summary>
    public string TeamId { get; set; } = string.Empty;

    /// <summary>Key ID for the Sign In with Apple private key.
    /// Flat/env key: <c>AUTH_APPLE_KEY_ID</c></summary>
    public string KeyId { get; set; } = string.Empty;

    /// <summary>Contents of the .p8 private key file downloaded from the Apple Developer portal.
    /// Flat/env key: <c>AUTH_APPLE_PRIVATE_KEY</c></summary>
    public string PrivateKey { get; set; } = string.Empty;

    /// <summary>OAuth callback URL. Defaults to <c>{BackendUrl}/auth/apple/callback</c> when not set.
    /// Flat/env key: <c>AUTH_APPLE_REDIRECT_URI</c></summary>
    public string? RedirectUri { get; set; }
}

/// <summary>
/// Relative route paths for OAuth callback endpoints, appended to the /auth group.
/// Example: "google/callback" maps to /auth/google/callback (default).
/// Override when your reverse proxy rewrites paths or you need non-standard routes.
/// </summary>
public class OAuthCallbackPaths
{
    public string Google   { get; set; } = "google/callback";
    public string GitHub   { get; set; } = "github/callback";
    public string Facebook { get; set; } = "facebook/callback";
    public string Apple    { get; set; } = "apple/callback";
}

public class RoleOptions
{
    /// <summary>
    /// If false (default), users can only have one role. Assigning a new role will remove existing ones.
    /// Hierarchical key: <c>Auth:Role:AllowMultipleRoles</c> | Flat/env key: <c>AUTH_ROLE_ALLOW_MULTIPLE</c>
    /// </summary>
    public bool AllowMultipleRoles { get; set; } = false;

    /// <summary>
    /// If true, user permissions and roles are cached in memory.
    /// Hierarchical key: <c>Auth:Role:EnablePermissionCaching</c> | Flat/env key: <c>AUTH_PERMISSION_CACHING_ENABLED</c>
    /// </summary>
    public bool EnablePermissionCaching { get; set; } = true;

    /// <summary>
    /// Cache duration in minutes (default: 5).
    /// Hierarchical key: <c>Auth:Role:PermissionCacheMinutes</c> | Flat/env key: <c>AUTH_PERMISSION_CACHE_MINUTES</c>
    /// </summary>
    public int PermissionCacheMinutes { get; set; } = 5;
}
public class SecurityHeadersOptions
{
    /// <summary>
    /// When true (default), security headers are injected into every response.
    /// Hierarchical key: <c>Auth:SecurityHeaders:Enable</c> | Flat/env key: <c>AUTH_SECURITY_HEADERS_ENABLED</c>
    /// </summary>
    public bool Enable { get; set; } = true;

    /// <summary>
    /// Content-Security-Policy header value. Defaults to <c>"default-src 'self'"</c>.
    /// Hierarchical key: <c>Auth:SecurityHeaders:ContentSecurityPolicy</c> | Flat/env key: <c>AUTH_SECURITY_HEADERS_CSP</c>
    /// </summary>
    public string ContentSecurityPolicy { get; set; } = "default-src 'self'";
}

public class EmailConfirmationOptions
{
    /// <summary>
    /// Emails a code after registration and maps <c>/auth/email/send-code</c> and <c>/auth/email/confirm</c> (default: false).
    /// The mail settings, code lifetime, attempts and cooldown are shared with <see cref="PasswordResetOptions"/>.
    /// Hierarchical key: <c>Auth:EmailConfirmation:Enabled</c> | Flat/env key: <c>AUTH_EMAIL_CONFIRMATION_ENABLED</c>
    /// </summary>
    public bool Enabled { get; set; } = false;
}

public class PasswordResetOptions
{
    /// <summary>
    /// Whether the forgot/reset password feature is enabled (default: false).
    /// Hierarchical key: <c>Auth:PasswordReset:Enabled</c> | Flat/env key: <c>AUTH_PASSWORD_RESET_ENABLED</c>
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Supported providers: <c>"mailgun"</c>, <c>"brevo"</c>, or <c>"smtp"</c> (default: <c>"smtp"</c>).
    /// Hierarchical key: <c>Auth:PasswordReset:MailProvider</c> | Flat/env key: <c>AUTH_MAIL_PROVIDER</c>
    /// </summary>
    public string MailProvider { get; set; } = "smtp";

    /// <summary>
    /// Brevo API key.
    /// Hierarchical key: <c>Auth:PasswordReset:BrevoApiKey</c> | Flat/env key: <c>AUTH_BREVO_API_KEY</c>
    /// </summary>
    public string BrevoApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Cooldown between resending OTP codes in seconds (default: 60).
    /// Hierarchical key: <c>Auth:PasswordReset:ResendCooldownSeconds</c> | Flat/env key: <c>AUTH_PASSWORD_RESET_RESEND_COOLDOWN</c>
    /// </summary>
    public int ResendCooldownSeconds { get; set; } = 60;

    /// <summary>
    /// Maximum failed verification attempts before the OTP is invalidated (default: 5).
    /// After this limit the user must request a new OTP.
    /// Hierarchical key: <c>Auth:PasswordReset:MaxOtpVerifyAttempts</c> | Flat/env key: <c>AUTH_PASSWORD_RESET_MAX_OTP_ATTEMPTS</c>
    /// </summary>
    public int MaxOtpVerifyAttempts { get; set; } = 5;

    /// <summary>
    /// OTP validity window in minutes (default: 10).
    /// Hierarchical key: <c>Auth:PasswordReset:OtpExpiryMinutes</c> | Flat/env key: <c>AUTH_PASSWORD_RESET_OTP_EXPIRY_MINUTES</c>
    /// </summary>
    public int OtpExpiryMinutes { get; set; } = 10;

    /// <summary>
    /// Mailgun sending domain.
    /// Hierarchical key: <c>Auth:PasswordReset:MailgunDomain</c> | Flat/env key: <c>AUTH_MAILGUN_DOMAIN</c>
    /// </summary>
    public string MailgunDomain { get; set; } = string.Empty;

    /// <summary>
    /// Mailgun API key.
    /// Hierarchical key: <c>Auth:PasswordReset:MailgunApiKey</c> | Flat/env key: <c>AUTH_MAILGUN_API_KEY</c>
    /// </summary>
    public string MailgunApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Sender "From" address. Defaults to <c>noreply@{MailgunDomain}</c>.
    /// Hierarchical key: <c>Auth:PasswordReset:FromAddress</c> | Flat/env key: <c>AUTH_MAILGUN_FROM</c>
    /// </summary>
    public string? FromAddress { get; set; }

    /// <summary>
    /// SMTP settings — see <see cref="SmtpOptions"/>.
    /// Hierarchical keys: <c>Auth:PasswordReset:Smtp:{Host,Port,Username,Password,UseSsl}</c>
    /// Flat/env keys: <c>AUTH_SMTP_HOST</c>, <c>AUTH_SMTP_PORT</c>, <c>AUTH_SMTP_USER</c>, <c>AUTH_SMTP_PASSWORD</c>, <c>AUTH_SMTP_USE_SSL</c>
    /// </summary>
    public SmtpOptions Smtp { get; set; } = new();
}

public class SmtpOptions
{
    /// <summary>SMTP server hostname or IP (e.g. <c>smtp.gmail.com</c>).
    /// Flat/env key: <c>AUTH_SMTP_HOST</c></summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>SMTP server port (default: 587 for STARTTLS; use 465 for SSL).
    /// Flat/env key: <c>AUTH_SMTP_PORT</c></summary>
    public int Port { get; set; } = 587;

    /// <summary>SMTP authentication username (usually an email address).
    /// Flat/env key: <c>AUTH_SMTP_USER</c></summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>SMTP authentication password or app password.
    /// Flat/env key: <c>AUTH_SMTP_PASSWORD</c></summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Use SSL/TLS for the SMTP connection (default: true).
    /// Flat/env key: <c>AUTH_SMTP_USE_SSL</c></summary>
    public bool UseSsl { get; set; } = true;
}

public class RegisterOptions
{
    /// <summary>
    /// If true (default), anyone can hit the /register endpoint.
    /// If false, only authenticated SuperAdmins can register new users.
    /// Hierarchical key: <c>Auth:Register:AllowAnonymous</c> | Flat/env key: <c>AUTH_REGISTER_ALLOW_ANONYMOUS</c>
    /// </summary>
    public bool AllowAnonymous { get; set; } = true;

    /// <summary>
    /// When true (default), registration logs the user in: access and refresh token, as after a login. Never when a logged-in caller creates the user.
    /// Set to false to return only user info without a token (e.g. when email verification is required first).
    /// Hierarchical key: <c>Auth:Register:IssueTokenOnRegistration</c> | Flat/env key: <c>AUTH_REGISTER_ISSUE_TOKEN</c>
    /// </summary>
    public bool IssueTokenOnRegistration { get; set; } = true;
}

public class CorsOptions
{
    /// <summary>
    /// The name of the consumer's CORS policy to use.
    /// When set, the package calls <c>app.UseCors(policyName)</c> instead of registering its own policy.
    /// This lets the consumer fully own their CORS configuration.
    /// </summary>
    public string? PolicyName { get; set; }

    /// <summary>
    /// Comma-separated list of allowed origins.
    /// Used only as a fallback when <see cref="PolicyName"/> is not set.
    /// Hierarchical key: <c>Auth:Cors:AllowedOrigins</c> | Flat/env key: <c>AUTH_CORS_ALLOWED_ORIGINS</c>
    /// </summary>
    public List<string> AllowedOrigins { get; set; } = new();

    /// <summary>
    /// If true, translates to AllowAnyOrigin (DANGEROUS for prod).
    /// Used only as a fallback when <see cref="PolicyName"/> is not set.
    /// Hierarchical key: <c>Auth:Cors:AllowAnyOrigin</c> | Flat/env key: <c>AUTH_CORS_ALLOW_ANY_ORIGIN</c>
    /// </summary>
    public bool AllowAnyOrigin { get; set; } = false;
}
