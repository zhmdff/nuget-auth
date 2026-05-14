using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public abstract class BaseAuthService<TUser> where TUser : BaseAuthUser, new()
{
    protected readonly IUserRepository<TUser> _userRepository;
    protected readonly IUnitOfWork<TUser> _unitOfWork;
    protected readonly IAuthEventHandler _eventHandler;
    protected readonly IPermissionResolver _permissionResolver;
    protected readonly IPasswordHistoryRepository _passwordHistoryRepository;
    protected readonly IPasswordHasher _passwordHasher;
    protected readonly AuthPackageOptions _options;
    protected readonly ILogger _logger;

    protected BaseAuthService(AuthServiceDependencies<TUser> deps, ILogger logger)
    {
        _userRepository = deps.UserRepository;
        _unitOfWork = deps.UnitOfWork;
        _eventHandler = deps.EventHandler;
        _permissionResolver = deps.PermissionResolver;
        _passwordHistoryRepository = deps.PasswordHistoryRepository;
        _passwordHasher = deps.PasswordHasher;
        _options = deps.Options.Value;
        _logger = logger;
    }

    protected TResult ValidateRequest<TRequest, TResult>(TRequest request) 
        where TRequest : notnull
        where TResult : Result, new()
    {
        var validationErrors = InputValidator.Validate(request);
        if (validationErrors != null) return Result.FromValidation<TResult>(validationErrors);
        return new TResult { Success = true };
    }

    protected async Task<AuthResult> EnforcePasswordHistoryAsync(Guid userId, string newPassword)
    {
        if (_options.Password.PasswordHistoryLimit > 0)
        {
            var history = await _passwordHistoryRepository.GetRecentByUserIdAsync(userId, _options.Password.PasswordHistoryLimit);
            foreach (var h in history)
            {
                if (_passwordHasher.VerifyPassword(newPassword, h.PasswordHash))
                    return new AuthResult { Success = false, ErrorMessage = $"You cannot reuse any of your last {_options.Password.PasswordHistoryLimit} passwords" };
            }
        }
        return new AuthResult { Success = true };
    }

    protected async Task AddToPasswordHistoryAsync(Guid userId, string passwordHash)
    {
        await _passwordHistoryRepository.CreateAsync(new PasswordHistory
        {
            UserId = userId,
            PasswordHash = passwordHash,
            CreatedAt = DateTime.UtcNow
        });
    }

    protected AuthResult ValidatePasswordStrength(string password)
    {
        var error = PasswordValidator.Validate(password, _options.Password);
        if (error != null) return new AuthResult { Success = false, ErrorMessage = error };
        return new AuthResult { Success = true };
    }
}
