namespace Zhmdff.Auth;

internal static class RateLimitSupport
{
    /// <summary>net6 has no built-in rate limiter. Throws if the options ask for one, so nothing can
    /// silently run without brute-force protection. No-op on net7+.</summary>
    internal static void EnsureSupported(AuthPackageOptions options)
    {
#if !NET7_0_OR_GREATER
        if (options.RateLimit.EnableRateLimiting)
            throw new InvalidOperationException(
                "Auth:RateLimit:EnableRateLimiting (AUTH_RATELIMIT_ENABLED) is true, but the built-in rate limiter is not available on net6. " +
                "Set it to false and rate-limit /auth with a reverse proxy or the AspNetCoreRateLimit package, or run on net8.");
#endif
    }
}
