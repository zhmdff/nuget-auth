using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

/// <summary>
/// Resolves authorization policies named "permission:&lt;name&gt;" at runtime by building
/// a policy that requires the authenticated user to hold a JWT claim of type "permission"
/// with the specified value, or hold the SuperAdmin role (which intentionally carries no
/// permission claims — see <see cref="DefaultPermissionResolver.GetPermissionsAsync"/> —
/// and instead bypasses permission checks by role). All other policy names fall through to
/// the default provider.
/// </summary>
public class PermissionAuthorizationPolicyProvider : IAuthorizationPolicyProvider
{
    internal const string PolicyPrefix = "permission:";

    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionAuthorizationPolicyProvider(IOptions<AuthorizationOptions> options)
        => _fallback = new DefaultAuthorizationPolicyProvider(options);

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(PolicyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var permission = policyName[PolicyPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                    ctx.User.IsInRole(SuperAdminOptions.RoleName) ||
                    ctx.User.HasClaim(c => c.Type == "permission" && string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase)))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();
}
