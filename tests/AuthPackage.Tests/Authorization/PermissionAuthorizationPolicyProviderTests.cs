using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Options;
using Xunit;
using Zhmdff.Auth;

namespace Zhmdff.Auth.Tests.Authorization;

public class PermissionAuthorizationPolicyProviderTests
{
    private static PermissionAuthorizationPolicyProvider CreateProvider()
    {
        var options = Options.Create(new AuthorizationOptions());
        return new PermissionAuthorizationPolicyProvider(options);
    }

    private static async Task<bool> EvaluateAsync(AuthorizationPolicy policy, ClaimsPrincipal user)
    {
        var requirement = Assert.Single(policy.Requirements.OfType<AssertionRequirement>());
        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await requirement.HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task GetPolicyAsync_UserWithMatchingPermissionClaim_Succeeds()
    {
        var provider = CreateProvider();
        var policy = await provider.GetPolicyAsync("permission:orders.read");
        Assert.NotNull(policy);

        var identity = new ClaimsIdentity(new[] { new Claim("permission", "orders.read") }, "test");
        var user = new ClaimsPrincipal(identity);

        Assert.True(await EvaluateAsync(policy!, user));
    }

    [Fact]
    public async Task GetPolicyAsync_UserWithoutMatchingPermissionClaim_Fails()
    {
        var provider = CreateProvider();
        var policy = await provider.GetPolicyAsync("permission:orders.write");
        Assert.NotNull(policy);

        var identity = new ClaimsIdentity(new[] { new Claim("permission", "orders.read") }, "test");
        var user = new ClaimsPrincipal(identity);

        Assert.False(await EvaluateAsync(policy!, user));
    }

    [Fact]
    public async Task GetPolicyAsync_SuperAdminRole_SucceedsWithoutPermissionClaim()
    {
        var provider = CreateProvider();
        var policy = await provider.GetPolicyAsync("permission:employees.write");
        Assert.NotNull(policy);

        // SuperAdmin carries no permission claims by design (DefaultPermissionResolver.GetPermissionsAsync
        // short-circuits to empty for this role) — the policy must bypass via role instead.
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, SuperAdminOptions.RoleName) }, "test");
        var user = new ClaimsPrincipal(identity);

        Assert.True(await EvaluateAsync(policy!, user));
    }

    [Fact]
    public async Task GetPolicyAsync_UserWithNeitherClaimNorSuperAdminRole_Fails()
    {
        var provider = CreateProvider();
        var policy = await provider.GetPolicyAsync("permission:orders.read");
        Assert.NotNull(policy);

        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Technician") }, "test");
        var user = new ClaimsPrincipal(identity);

        Assert.False(await EvaluateAsync(policy!, user));
    }
}
