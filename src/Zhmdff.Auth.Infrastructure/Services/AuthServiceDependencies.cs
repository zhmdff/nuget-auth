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
