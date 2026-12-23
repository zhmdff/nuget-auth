using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class SocialLoginEmailTests
{
    private const string Email = "owner@example.com";

    private static Task<AuthResult> SocialAsync(SqliteAuthHost host, bool verified, string? email = Email, string provider = "Google", string id = "owner-google") =>
        host.CallAsync(a => a.SocialLoginAsync(
            new SocialUserInfo { Provider = provider, ProviderUserId = id, Email = email, EmailVerified = verified }, SqliteAuthHost.Metadata));

    private static Task<AuthResult> LoginAsync(SqliteAuthHost host, bool remember = false) =>
        host.CallAsync(a => a.LoginAsync(new LoginRequest(Email, SqliteAuthHost.Password, remember), SqliteAuthHost.Metadata));

    // Replacing on or off must not matter for any of these: only the "unconfirmed and proven" case depends on it.
    [Theory]
    [InlineData(true, true, true, true)]     // proven, confirmed, has a password
    [InlineData(false, true, true, true)]    // not proven
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, true, false)]   // proven and unconfirmed, but the option is off
    public async Task ExistingAccount_AsksForThePassword(bool verified, bool confirmed, bool hasPassword, bool replaceOn)
    {
        using var host = new SqliteAuthHost(o => o.OAuth.ReplaceUnconfirmedAccounts = replaceOn);
        var user = await host.CreateUserAsync(Email, u =>
        {
            u.EmailConfirmed = confirmed;
            if (!hasPassword) u.PasswordHash = BaseAuthUser.NoPasswordHash;
        });

        var result = await SocialAsync(host, verified);

        Assert.True(result.LinkRequired);
        Assert.NotNull(result.LinkToken);
        Assert.Null(result.AccessToken);
        Assert.Equal(0, await host.DbAsync(db => db.UserSocialAccounts.CountAsync()));
        Assert.Equal(user.PasswordHash, (await host.GetUserAsync(user.Id)).PasswordHash);
    }

    [Fact]
    public async Task ConfirmedSocialOnlyAccount_IsLinkedDirectly()
    {
        using var host = new SqliteAuthHost();
        var user = await host.CreateUserAsync(Email, u =>
        {
            u.EmailConfirmed = true;
            u.PasswordHash = BaseAuthUser.NoPasswordHash;
            u.SocialAccounts.Add(new UserSocialAccount { Provider = "Apple", ProviderUserId = "apple-1" });
        });

        var result = await SocialAsync(host, verified: true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(user.Id, result.User!.Id);
        Assert.Equal(new[] { "Apple", "Google" }, result.User.SocialAccounts.Select(s => s.Provider).OrderBy(p => p));
    }

    [Fact]
    public async Task RealOwner_TakesOverAnUnconfirmedAccount_AndTheAttackerLosesEveryWayIn()
    {
        using var host = new SqliteAuthHost(o => { o.OAuth.ReplaceUnconfirmedAccounts = true; o.DeviceTrust.Enabled = true; });
        var user = await host.CreateUserAsync(Email, u =>
        {
            u.PhoneNumber = "+994501234567";
            u.NormalizedPhoneNumber = IdentifierHelper.NormalizePhone(u.PhoneNumber);
            u.SocialAccounts.Add(new UserSocialAccount { Provider = "Google", ProviderUserId = "attacker-google" });
        });
        var attacker = await LoginAsync(host, remember: true);
        Assert.NotNull(attacker.DeviceToken);

        var owner = await SocialAsync(host, verified: true);

        Assert.True(owner.Success, owner.ErrorMessage);
        Assert.Equal(user.Id, owner.User!.Id);
        Assert.Single(owner.User.SocialAccounts);
        var stored = await host.GetUserAsync(user.Id);
        Assert.True(stored.EmailConfirmed);
        Assert.Null(stored.PhoneNumber);
        Assert.Null(stored.NormalizedPhoneNumber);

        Assert.False((await LoginAsync(host)).Success);
        Assert.False((await host.CallAsync(a => a.RefreshTokenAsync(attacker.RefreshToken!, SqliteAuthHost.Metadata))).Success);
        Assert.False((await host.CallAsync(a => a.RedeemDeviceTrustTokenAsync(attacker.DeviceToken!, SqliteAuthHost.Metadata))).Success);
        Assert.NotEqual(user.Id, (await SocialAsync(host, verified: false, email: null, id: "attacker-google")).User!.Id);

        // The owner's own session is untouched.
        Assert.True((await host.CallAsync(a => a.RefreshTokenAsync(owner.RefreshToken!, SqliteAuthHost.Metadata))).Success);
    }

    [Fact]
    public async Task RealOwner_DoesNotNeedTheAttackersTwoFactorCode()
    {
        using var host = new SqliteAuthHost(o => o.OAuth.ReplaceUnconfirmedAccounts = true);
        await host.CreateUserAsync(Email, u => { u.TwoFactorEnabled = true; u.TwoFactorSecret = "JBSWY3DPEHPK3PXP"; });

        var owner = await SocialAsync(host, verified: true);

        Assert.True(owner.Success, owner.ErrorMessage);
        Assert.False(owner.RequiresTwoFactor);
        Assert.NotNull(owner.AccessToken);
    }

    [Fact]
    public async Task UnconfirmedSuperAdmin_IsNeverTakenOver()
    {
        using var host = new SqliteAuthHost(o => o.OAuth.ReplaceUnconfirmedAccounts = true);
        var user = await host.CreateUserAsync(Email);
        await host.DbAsync(async db =>
        {
            var role = new Role { Name = SuperAdminOptions.RoleName, NormalizedName = "SUPERADMIN" };
            db.Roles.Add(role);
            db.UserRoles.Add(new UserRole { UserId = user.Id, Role = role });
            return await db.SaveChangesAsync();
        });

        Assert.True((await SocialAsync(host, verified: true)).LinkRequired);
        Assert.Equal(user.PasswordHash, (await host.GetUserAsync(user.Id)).PasswordHash);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task TwoUsersWithoutAnEmail_CanBothRegister(string? email)
    {
        using var host = new SqliteAuthHost();
        var first = await SocialAsync(host, verified: true, email, id: "a");
        var second = await SocialAsync(host, verified: true, email, id: "b");

        Assert.True(first.Success, first.ErrorMessage);
        Assert.True(second.Success, second.ErrorMessage);
        Assert.NotEqual(first.User!.Id, second.User!.Id);
        Assert.Null(first.User.Email);
        Assert.False(first.User.EmailConfirmed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NewUser_IsConfirmedOnlyWhenTheProviderVerifiedTheEmail(bool verified)
    {
        using var host = new SqliteAuthHost();
        Assert.Equal(verified, (await SocialAsync(host, verified)).User!.EmailConfirmed);
    }
}
