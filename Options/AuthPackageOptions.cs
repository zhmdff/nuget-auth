namespace AuthPackage.Options
{
    public class AuthPackageOptions
    {
        public JwtSettings JwtSettings { get; set; } = new();
        public SecuritySettings SecuritySettings { get; set; } = new();
        public CookieSettings CookieSettings { get; set; } = new();
    }

    public class JwtSettings
    {
        public string Secret { get; set; } = string.Empty;
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
        public int AccessTokenExpirationMinutes { get; set; } = 15;
        public int RefreshTokenExpirationDays { get; set; } = 7;
    }

    public class SecuritySettings
    {
        public int MaxFailedLoginAttempts { get; set; } = 5;
        public int LockoutDurationMinutes { get; set; } = 15;
        public bool EnableAuditLogging { get; set; } = true;
        public bool EnableSecurityAlerts { get; set; } = true;
        public bool EnableTokenFamilyTracking { get; set; } = true;
    }

    public class CookieSettings
    {
        public string CookieName { get; set; } = "refreshToken";
        public bool HttpOnly { get; set; } = true;
        public bool Secure { get; set; } = true;
        public string SameSite { get; set; } = "None"; // None, Lax, Strict
        public string Path { get; set; } = "/api";
        public bool IsEssential { get; set; } = true;
    }
}
