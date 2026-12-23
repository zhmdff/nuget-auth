using OtpNet;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class MfaLockoutTests : IDisposable
{
    private const string Email = "mfa@example.com";
    private readonly byte[] _secret = KeyGeneration.GenerateRandomKey(20);
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<ZhmdffAuthUser> CreateMfaUserAsync(Action<ZhmdffAuthUser>? configure = null) => _host.CreateUserAsync(Email, u =>
    {
        u.TwoFactorEnabled = true;
        u.TwoFactorSecret = Base32Encoding.ToString(_secret);
        configure?.Invoke(u);
    });

    private string CorrectCode() => new Totp(_secret).ComputeTotp();

    // "not-it" can never match a six-digit code.
    private Task<AuthResult> VerifyAsync(Guid userId, string code = "not-it") =>
        _host.CallAsync(a => a.VerifyTwoFactorAsync(userId, code, SqliteAuthHost.Metadata));

    private Task<AuthResult> LoginAsync() =>
        _host.CallAsync(a => a.LoginAsync(new LoginRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata));

    [Fact]
    public async Task FiveWrongCodes_LockTheAccount_AndRefuseTheCorrectCode()
    {
        var user = await CreateMfaUserAsync();
        for (var i = 0; i < 5; i++) await VerifyAsync(user.Id);

        var result = await VerifyAsync(user.Id, CorrectCode());

        Assert.False(result.Success);
        Assert.Null(result.AccessToken);
        Assert.NotNull(result.LockoutEnd);
    }

    [Fact]
    public async Task PasswordLogin_DoesNotClearWrongCodeCounter()
    {
        var user = await CreateMfaUserAsync();
        for (var i = 0; i < 3; i++) await VerifyAsync(user.Id);

        Assert.True((await LoginAsync()).RequiresTwoFactor);

        Assert.Equal(3, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }

    [Fact]
    public async Task CorrectCode_LogsIn_AndClearsCounter()
    {
        var user = await CreateMfaUserAsync();
        await VerifyAsync(user.Id);

        var result = await VerifyAsync(user.Id, CorrectCode());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.AccessToken);
        Assert.Equal(0, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task SuspendedOrDeletedUser_IsRefused(bool isActive, bool isDeleted)
    {
        var user = await CreateMfaUserAsync(u => { u.IsActive = isActive; u.IsDeleted = isDeleted; });

        var result = await VerifyAsync(user.Id, CorrectCode());

        Assert.False(result.Success);
        Assert.Null(result.AccessToken);
    }
}
