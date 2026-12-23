using OtpNet;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class MfaTests : IDisposable
{
    private const string Email = "mfa@example.com";
    private readonly byte[] _secret = KeyGeneration.GenerateRandomKey(20);
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<ZhmdffAuthUser> CreateMfaUserAsync() => _host.CreateUserAsync(Email, u =>
    {
        u.TwoFactorEnabled = true;
        u.TwoFactorSecret = Base32Encoding.ToString(_secret);
    });

    private string CorrectCode() => new Totp(_secret).ComputeTotp();

    // "not-it" can never match a six-digit code.
    private Task<AuthResult> VerifyAsync(string token, string code = "not-it") =>
        _host.CallAsync(a => a.VerifyTwoFactorAsync(token, code, SqliteAuthHost.Metadata));

    private Task<AuthResult> LoginAsync() =>
        _host.CallAsync(a => a.LoginAsync(new LoginRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata));

    private async Task<string> GetMfaTokenAsync() => (await LoginAsync()).MfaToken!;

    [Fact]
    public async Task Login_AnswersWithATokenOnly()
    {
        await CreateMfaUserAsync();

        var result = await LoginAsync();

        Assert.True(result.RequiresTwoFactor);
        Assert.NotNull(result.MfaToken);
        Assert.Null(result.User);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RefreshToken);
    }

    [Fact]
    public async Task CorrectCode_WithoutAValidToken_IsRefused()
    {
        var user = await CreateMfaUserAsync();

        foreach (var token in new[] { user.Id.ToString(), "made-up", "", null! })
            Assert.False((await VerifyAsync(token, CorrectCode())).Success);
    }

    [Fact]
    public async Task CorrectCode_LogsInOnce_AndClearsCounter()
    {
        var user = await CreateMfaUserAsync();
        var token = await GetMfaTokenAsync();
        Assert.Null((await VerifyAsync(token)).User);

        var result = await VerifyAsync(token, CorrectCode());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.AccessToken);
        Assert.Equal(0, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
        Assert.False((await VerifyAsync(token, CorrectCode())).Success);
    }

    [Fact]
    public async Task FiveWrongCodes_EndTheAttempt_AndLockTheAccount()
    {
        var user = await CreateMfaUserAsync();
        var token = await GetMfaTokenAsync();
        for (var i = 0; i < 5; i++) await VerifyAsync(token);

        Assert.NotNull((await _host.GetUserAsync(user.Id)).LockoutEnd);
        await _host.UpdateUserAsync(user.Id, u => { u.LockoutEnd = null; u.FailedLoginAttempts = 0; });

        Assert.False((await VerifyAsync(token, CorrectCode())).Success);
    }

    [Fact]
    public async Task ParallelWrongCodes_AreCheckedFiveTimesOnly()
    {
        var user = await CreateMfaUserAsync();
        var token = await GetMfaTokenAsync();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => VerifyAsync(token))));

        Assert.Equal(5, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }

    [Fact]
    public async Task PasswordLogin_DoesNotClearWrongCodeCounter()
    {
        var user = await CreateMfaUserAsync();
        var token = await GetMfaTokenAsync();
        for (var i = 0; i < 3; i++) await VerifyAsync(token);

        Assert.True((await LoginAsync()).RequiresTwoFactor);

        Assert.Equal(3, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task SuspendedOrDeletedUser_IsRefused(bool isActive, bool isDeleted)
    {
        var user = await CreateMfaUserAsync();
        var token = await GetMfaTokenAsync();
        await _host.UpdateUserAsync(user.Id, u => { u.IsActive = isActive; u.IsDeleted = isDeleted; });

        var result = await VerifyAsync(token, CorrectCode());

        Assert.False(result.Success);
        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task Setup_ThenEnable_NeedsACorrectCode_AndCannotReplaceAWorkingSecret()
    {
        var user = await _host.CreateUserAsync(Email);
        var setup = await _host.CallAsync(a => a.SetupTwoFactorAsync(user.Id, SqliteAuthHost.Metadata));
        Task<AuthResult> EnableAsync(string code) => _host.CallAsync(a => a.EnableTwoFactorAsync(user.Id, code, SqliteAuthHost.Metadata));

        Assert.False((await EnableAsync("not-it")).Success);
        Assert.False((await _host.GetUserAsync(user.Id)).TwoFactorEnabled);

        var enabled = await EnableAsync(new Totp(Base32Encoding.ToBytes(setup.SharedKey)).ComputeTotp());
        Assert.True(enabled.Success, enabled.ErrorMessage);
        Assert.True((await _host.GetUserAsync(user.Id)).TwoFactorEnabled);

        Assert.False((await _host.CallAsync(a => a.SetupTwoFactorAsync(user.Id, SqliteAuthHost.Metadata))).Success);
        Assert.Equal(setup.SharedKey, (await _host.GetUserAsync(user.Id)).TwoFactorSecret);
    }
}
