using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

/// <summary>What someone who has only a user's access token must not be able to do.</summary>
public sealed class StolenAccessTokenTests : IDisposable
{
    private const string Email = "user@example.com";
    private const string NewPassword = "Another123!";
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<AuthResult> ChangeAsync(Guid id, string current) =>
        _host.CallAsync(a => a.ChangePasswordAsync(id, current, NewPassword, SqliteAuthHost.Metadata));

    private Task<AuthResult> DisableAsync(Guid id, string code) =>
        _host.CallAsync(a => a.DisableTwoFactorAsync(id, code, SqliteAuthHost.Metadata));

    [Theory]
    [InlineData("")]
    [InlineData("anything")]
    [InlineData(BaseAuthUser.NoPasswordHash)]
    public async Task SocialOnlyAccount_GetsNoPassword_WithoutTheEmailCode(string current)
    {
        var user = await _host.CreateUserAsync(Email, u => u.PasswordHash = BaseAuthUser.NoPasswordHash);

        Assert.False((await ChangeAsync(user.Id, current)).Success);
        Assert.False((await _host.GetUserAsync(user.Id)).HasPassword);

        await _host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), SqliteAuthHost.Metadata));
        var reset = await _host.CallAsync(a => a.ResetPasswordAsync(new ResetPasswordRequest(Email, _host.Mail.Codes[^1], NewPassword), SqliteAuthHost.Metadata));
        Assert.True(reset.Success, reset.ErrorMessage);
        Assert.True((await _host.GetUserAsync(user.Id)).HasPassword);
    }

    [Fact]
    public async Task GuessingTheCurrentPassword_LocksTheAccount()
    {
        var user = await _host.CreateUserAsync(Email);
        for (var i = 0; i < 5; i++) Assert.False((await ChangeAsync(user.Id, "wrong")).Success);

        Assert.NotNull((await ChangeAsync(user.Id, SqliteAuthHost.Password)).LockoutEnd);
        Assert.True(BCrypt.Net.BCrypt.Verify(SqliteAuthHost.Password, (await _host.GetUserAsync(user.Id)).PasswordHash));
    }

    [Fact]
    public async Task TheRightCurrentPassword_StillWorks()
    {
        var user = await _host.CreateUserAsync(Email);
        Assert.False((await ChangeAsync(user.Id, "wrong")).Success);
        Assert.True((await ChangeAsync(user.Id, SqliteAuthHost.Password)).Success);
    }

    [Fact]
    public async Task GuessingTheCodeThatTurnsOff2Fa_LocksTheAccount()
    {
        var user = await _host.CreateUserAsync(Email, u => { u.TwoFactorEnabled = true; u.TwoFactorSecret = "JBSWY3DPEHPK3PXP"; });
        var code = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes("JBSWY3DPEHPK3PXP")).ComputeTotp();

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => DisableAsync(user.Id, "abcdef")));

        Assert.NotNull((await DisableAsync(user.Id, code)).LockoutEnd);
        Assert.True((await _host.GetUserAsync(user.Id)).TwoFactorEnabled);
    }

    [Fact]
    public async Task DisableTwoFactor_IsRefused_WhenItIsOff()
    {
        var user = await _host.CreateUserAsync(Email);
        Assert.False((await DisableAsync(user.Id, "123456")).Success);
    }
}
