using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class SocialAccountsLoadedTests : IDisposable
{
    private const string Email = "social@example.com";
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<ZhmdffAuthUser> CreateGoogleUserAsync(bool withPassword = true) => _host.CreateUserAsync(Email, u =>
    {
        if (!withPassword) u.PasswordHash = "!SOCIAL_LOGIN_NO_PASSWORD";
        u.SocialAccounts.Add(new UserSocialAccount { Provider = "Google", ProviderUserId = "google-1" });
    });

    private Task<AuthResult> UnlinkAsync(Guid userId) =>
        _host.CallAsync(a => a.UnlinkSocialAccountAsync(userId, "google", SqliteAuthHost.Metadata));

    private Task<int> LinkCountAsync() => _host.DbAsync(db => db.UserSocialAccounts.CountAsync());

    [Fact]
    public async Task UserWithPassword_CanUnlinkGoogle()
    {
        var user = await CreateGoogleUserAsync();
        var result = await UnlinkAsync(user.Id);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Fact]
    public async Task UserWithOnlyGoogle_CannotUnlinkIt()
    {
        var user = await CreateGoogleUserAsync(withPassword: false);
        var result = await UnlinkAsync(user.Id);
        Assert.False(result.Success);
        Assert.StartsWith("Cannot unlink the only login method", result.ErrorMessage);
        Assert.Equal(1, await LinkCountAsync());
    }

    [Fact]
    public async Task LoginAndRefresh_ListTheLinkedProviders()
    {
        await CreateGoogleUserAsync();

        var login = await _host.CallAsync(a => a.LoginAsync(new LoginRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata));
        Assert.Equal("Google", Assert.Single(login.User!.SocialAccounts).Provider);

        var refresh = await _host.CallAsync(a => a.RefreshTokenAsync(login.RefreshToken!, SqliteAuthHost.Metadata));
        Assert.Equal("Google", Assert.Single(refresh.User!.SocialAccounts).Provider);
    }

    [Fact]
    public async Task UserWithOnlyGoogle_CanAddAPasswordWithAnEmailedCode()
    {
        await CreateGoogleUserAsync(withPassword: false);
        await _host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), SqliteAuthHost.Metadata));

        var reset = await _host.CallAsync(a => a.ResetPasswordAsync(
            new ResetPasswordRequest(Email, Assert.Single(_host.Mail.Codes), SqliteAuthHost.Password), SqliteAuthHost.Metadata));

        Assert.True(reset.Success, reset.ErrorMessage);
    }
}
