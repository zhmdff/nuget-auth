using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

/// <summary>
/// Aggregates common dependencies used by various authentication services to reduce constructor bloat.
/// </summary>
public record AuthServiceDependencies<TUser>(
    IUserRepository<TUser> UserRepository,
    IRefreshTokenRepository RefreshTokenRepository,
    IPasswordResetOtpRepository OtpRepository,
    IPasswordHistoryRepository PasswordHistoryRepository,
    IRoleRepository RoleRepository,
    IAuditLogger AuditLogger,
    IAuthEventHandler EventHandler,
    IPermissionResolver PermissionResolver,
    ITokenGenerator TokenGenerator,
    IPasswordHasher PasswordHasher,
    ILockoutPolicy LockoutPolicy,
    IUnitOfWork<TUser> UnitOfWork,
    IOptions<AuthPackageOptions> Options
) where TUser : BaseAuthUser, new();

internal static class LockoutExtensions
{
    /// <summary>Counts and saves a failed attempt; raises the lock event and audit entry when it locks the account.</summary>
    public static async Task RecordFailedAttemptAsync<TUser>(
        this AuthServiceDependencies<TUser> deps, TUser user, RequestMetadata metadata, string? identifier, string reason)
        where TUser : BaseAuthUser, new()
    {
        var wasLockedBefore = deps.LockoutPolicy.IsLockedOut(user);
        deps.LockoutPolicy.RecordFailedAttempt(user);

        if (!wasLockedBefore && deps.LockoutPolicy.IsLockedOut(user))
        {
            await deps.EventHandler.OnAccountLockedAsync(user);
            await deps.AuditLogger.LogAsync(
                "AccountLocked",
                true,
                "User",
                user.Id.ToString(),
                reason,
                user.Id,
                metadata.IpAddress,
                metadata.UserAgent,
                identifier,
                null,
                false); // Batch save with the SaveChangesAsync below
        }

        await deps.UnitOfWork.SaveChangesAsync();
    }
}
