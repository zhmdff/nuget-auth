using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace Zhmdff.Auth;

/// <summary>
/// Attribute for controller actions. Translates to the "permission:&lt;name&gt;" dynamic policy
/// resolved by <see cref="PermissionAuthorizationPolicyProvider"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class RequirePermissionAttribute : Attribute, IAuthorizeData
{
    public RequirePermissionAttribute(string permission)
    {
        Policy = $"{PermissionAuthorizationPolicyProvider.PolicyPrefix}{permission}";
    }

    public string? Policy { get; set; }
    public string? Roles { get; set; }
    public string? AuthenticationSchemes { get; set; }
}

/// <summary>
/// Extension methods for wiring permission checks onto minimal-API endpoint builders.
/// </summary>
public static class PermissionEndpointExtensions
{
    /// <summary>
    /// Requires the authenticated user to hold a JWT "permission" claim equal to
    /// <paramref name="permission"/>. Example: <c>.RequirePermission("orders.void")</c>
    /// </summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder
        => builder.RequireAuthorization($"{PermissionAuthorizationPolicyProvider.PolicyPrefix}{permission}");
}
