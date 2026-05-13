using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public abstract class BaseAuthService<TUser> where TUser : BaseAuthUser, new()
{
    protected readonly IUserRepository<TUser> _userRepository;
    protected readonly IUnitOfWork<TUser> _unitOfWork;
    protected readonly IAuthEventHandler _eventHandler;
    protected readonly IPermissionResolver _permissionResolver;
    protected readonly AuthPackageOptions _options;
    protected readonly ILogger _logger;

    protected BaseAuthService(AuthServiceDependencies<TUser> deps, ILogger logger)
    {
        _userRepository = deps.UserRepository;
        _unitOfWork = deps.UnitOfWork;
        _eventHandler = deps.EventHandler;
        _permissionResolver = deps.PermissionResolver;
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
}
