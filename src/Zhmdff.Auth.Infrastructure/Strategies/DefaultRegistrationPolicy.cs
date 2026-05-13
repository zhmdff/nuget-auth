using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

public class DefaultRegistrationPolicy<TUser> : IRegistrationPolicy<TUser> where TUser : BaseAuthUser
{
    private readonly AuthPackageOptions _options;
    private readonly RegisterOptions _registerOptions;
    private readonly IPermissionResolver _permissionResolver;

    public DefaultRegistrationPolicy(
        RegisterOptions registerOptions,
        IOptions<AuthPackageOptions> options,
        IPermissionResolver permissionResolver)
    {
        _registerOptions = registerOptions;
        _options = options.Value;
        _permissionResolver = permissionResolver;
    }

    public async Task<Result> ValidateRegistrationAsync(RegisterRequest request, ClaimsPrincipal? caller = null)
    {
        if (_options.Preset == AuthPreset.Solo)
        {
            return Result.Failure("Registration is disabled in Solo mode.");
        }

        if (_options.Preset == AuthPreset.Restricted)
        {
            if (caller == null || !caller.Identity?.IsAuthenticated == true)
            {
                return Result.Failure("Only SuperAdmins can register users in Restricted mode.");
            }

            var roles = caller.FindAll(ClaimTypes.Role).Select(c => c.Value);
            if (!_permissionResolver.IsSuperAdmin(roles))
            {
                return Result.Failure("Only SuperAdmins can register users in Restricted mode.");
            }
        }

        if (!_registerOptions.AllowAnonymous && (caller == null || !caller.Identity?.IsAuthenticated == true))
        {
            return Result.Failure("Anonymous registration is disabled.");
        }

        return await Task.FromResult(Result.Succeeded());
    }
}