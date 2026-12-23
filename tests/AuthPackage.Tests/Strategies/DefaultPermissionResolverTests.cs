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

    [Theory]
    [InlineData("admin@example.com", null)]
    [InlineData(null, "admin")]
    [InlineData(null, null)]
    [InlineData("", "")]
    public void IsSuperAdmin_User_EmptySetting_MatchesNobody(string? adminEmail, string? adminUsername)
    {
        var resolver = CreateResolver(adminEmail, adminUsername);
        Assert.False(resolver.IsSuperAdmin(new ZhmdffAuthUser { Email = "user@example.com" }));
        Assert.False(resolver.IsSuperAdmin(new ZhmdffAuthUser { UserName = "user" }));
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

    [Fact]
    public async Task GetPermissionsAsync_SuperAdmin_ReturnsEmptyWithoutDbQuery()
    {
        var roleRepo = new Mock<IRoleRepository>();
        var permRepo = new Mock<IPermissionRepository>();
        var options = new SuperAdminOptions { Email = "admin@example.com" };
        var resolver = new DefaultPermissionResolver(roleRepo.Object, permRepo.Object, options);

        roleRepo.Setup(r => r.GetRoleNamesByUserIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new[] { "SuperAdmin" });

        var permissions = await resolver.GetPermissionsAsync(Guid.NewGuid());

        Assert.Empty(permissions);
        permRepo.Verify(p => p.GetAllAsync(), Times.Never);
        permRepo.Verify(p => p.GetByUserIdAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task GetPermissionsAsync_RegularUser_QueriesDbAndReturnsPermissions()
    {
        var roleRepo = new Mock<IRoleRepository>();
        var permRepo = new Mock<IPermissionRepository>();
        var options = new SuperAdminOptions { Email = "admin@example.com" };
        var resolver = new DefaultPermissionResolver(roleRepo.Object, permRepo.Object, options);

        roleRepo.Setup(r => r.GetRoleNamesByUserIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new[] { "Manager" });
        permRepo.Setup(p => p.GetByUserIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new[] { new Permission { Name = "orders.read" } });

        var permissions = await resolver.GetPermissionsAsync(Guid.NewGuid());

        Assert.Contains("orders.read", permissions);
        permRepo.Verify(p => p.GetAllAsync(), Times.Never);
    }
}
