using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class ConfirmSocialLinkTests : IDisposable
{
    private const string Email = "link@example.com";
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<AuthResult> ConfirmAsync(string password = SqliteAuthHost.Password, string email = Email) =>
        _host.CallAsync(a => a.ConfirmSocialLinkAsync(
            new ConfirmLinkRequest(Email: email, Password: password, Provider: "Google", ProviderUserId: "google-1"),
            SqliteAuthHost.Metadata));

    private Task<int> LinkCountAsync() => _host.DbAsync(db => db.UserSocialAccounts.CountAsync());

    [Fact]
    public async Task WrongPasswords_LockTheAccount_ForLoginToo()
    {
        await _host.CreateUserAsync(Email);
        for (var i = 0; i < 5; i++) Assert.False((await ConfirmAsync("wrong")).Success);

        Assert.NotNull((await ConfirmAsync()).LockoutEnd);
        Assert.NotNull((await _host.CallAsync(a => a.LoginAsync(
            new LoginRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata))).LockoutEnd);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Fact]
    public async Task TwoFactorUser_GetsRequiresTwoFactor_AndNoTokens()
    {
        await _host.CreateUserAsync(Email, u => u.TwoFactorEnabled = true);

        var result = await ConfirmAsync();

        Assert.True(result.Success);
        Assert.True(result.RequiresTwoFactor);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RefreshToken);
        Assert.Equal(1, await LinkCountAsync());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task SuspendedOrDeletedUser_IsRefused(bool isActive, bool isDeleted)
    {
        await _host.CreateUserAsync(Email, u => { u.IsActive = isActive; u.IsDeleted = isDeleted; });

        Assert.False((await ConfirmAsync()).Success);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Fact]
    public async Task UnknownEmail_AnswersLikeAWrongPassword()
    {
        await _host.CreateUserAsync(Email);

        var wrongPassword = await ConfirmAsync("wrong");
        var unknownEmail = await ConfirmAsync(email: "nobody@example.com");

        Assert.Equal(wrongPassword.ErrorMessage, unknownEmail.ErrorMessage);
    }

    [Fact]
    public async Task CorrectPassword_LinksAndLogsIn_AndClearsCounter()
    {
        var user = await _host.CreateUserAsync(Email);
        await ConfirmAsync("wrong");

        var result = await ConfirmAsync();

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.AccessToken);
        Assert.Equal(1, await LinkCountAsync());
        Assert.Equal(0, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }
}
