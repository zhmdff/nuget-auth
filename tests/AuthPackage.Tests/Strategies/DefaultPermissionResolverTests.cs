using Xunit;
using Moq;
using Zhmdff.Auth;

namespace Zhmdff.Auth.Tests.Strategies;

public class DefaultPermissionResolverTests
{
    private static DefaultPermissionResolver CreateResolver(string? adminEmail = "admin@example.com", string? adminUsername = "admin")
    {
        var options = new SuperAdminOptions { Email = adminEmail, Username = adminUsername };
        var roleRepo = new Mock<IRoleRepository>();
        var permRepo = new Mock<IPermissionRepository>();
        return new DefaultPermissionResolver(roleRepo.Object, permRepo.Object, options);
    }

    [Fact]
    public void IsSuperAdmin_User_ExactEmailMatch_ReturnsTrue()
    {
        var resolver = CreateResolver(adminEmail: "admin@example.com");
        var user = new ZhmdffAuthUser { Email = "admin@example.com", UserName = "other" };
        Assert.True(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_CaseInsensitiveEmail_ReturnsTrue()
    {
        var resolver = CreateResolver(adminEmail: "Admin@Example.COM");
        var user = new ZhmdffAuthUser { Email = "admin@example.com", UserName = "other" };
        Assert.True(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_ExactUsernameMatch_ReturnsTrue()
    {
        var resolver = CreateResolver(adminUsername: "superadmin");
        var user = new ZhmdffAuthUser { Email = "other@example.com", UserName = "superadmin" };
        Assert.True(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_CaseInsensitiveUsername_ReturnsTrue()
    {
        var resolver = CreateResolver(adminUsername: "SuperAdmin");
        var user = new ZhmdffAuthUser { Email = "other@example.com", UserName = "superadmin" };
        Assert.True(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_NoMatch_ReturnsFalse()
    {
        var resolver = CreateResolver(adminEmail: "admin@example.com", adminUsername: "admin");
        var user = new ZhmdffAuthUser { Email = "other@example.com", UserName = "other" };
        Assert.False(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_NullEmailAndUsername_ReturnsFalse()
    {
        var resolver = CreateResolver(adminEmail: "admin@example.com");
        var user = new ZhmdffAuthUser { Email = null, UserName = null };
        Assert.False(resolver.IsSuperAdmin(user));
    }

    [Fact]
    public void IsSuperAdmin_User_NullConfigEmail_ReturnsFalseForEmailCheck()
    {
        var resolver = CreateResolver(adminEmail: null, adminUsername: "admin");
        var user = new ZhmdffAuthUser { Email = "anything@example.com", UserName = "other" };
        Assert.False(resolver.IsSuperAdmin(user));
    }
}
