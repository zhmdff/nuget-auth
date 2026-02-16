namespace AuthPackage.Core.Options;

public class AuthPackageOptions
{
    public JwtOptions Jwt { get; set; } = new();
    public RefreshTokenOptions RefreshToken { get; set; } = new();
    public LockoutOptions Lockout { get; set; } = new();
    public AuditOptions Audit { get; set; } = new();
    public CookieOptions Cookie { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();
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
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;
}

public class RefreshTokenOptions
{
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

public class CookieOptions
{
    public bool UseCookies { get; set; } = true;
    public string CookieName { get; set; } = "RefreshToken";
    public bool HttpOnly { get; set; } = true;
    public bool Secure { get; set; } = true;
    public string SameSite { get; set; } = "Lax";
}
