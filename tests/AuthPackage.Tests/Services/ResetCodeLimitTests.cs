using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class ResetCodeLimitTests : IDisposable
{
    private const string Email = "reset@example.com";
    private const string NewPassword = "NewPassword123!";
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<AuthResult> ForgotAsync() =>
        _host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), SqliteAuthHost.Metadata));

    private Task<AuthResult> ResetAsync(string code, string password = NewPassword) =>
        _host.CallAsync(a => a.ResetPasswordAsync(new ResetPasswordRequest(Email, code, password), SqliteAuthHost.Metadata));

    private Task<AuthResult> VerifyAsync(string code) =>
        _host.CallAsync(a => a.VerifyResetCodeAsync(new VerifyResetCodeRequest(Email, code), SqliteAuthHost.Metadata));

    private async Task<(string Code, string Wrong)> IssueCodeAsync()
    {
        await _host.CreateUserAsync(Email);
        await ForgotAsync();
        var code = _host.Mail.Codes.Single();
        return (code, code == "000000" ? "111111" : "000000");
    }

    private Task<int> AttemptCountAsync() =>
        _host.DbAsync(db => db.PasswordResetOtps.Select(o => o.AttemptCount).SingleAsync());

    [Fact]
    public async Task ResetPassword_FiveWrongCodes_RefusesCorrectCode()
    {
        var (code, wrong) = await IssueCodeAsync();
        for (var i = 0; i < 5; i++) Assert.False((await ResetAsync(wrong)).Success);

        Assert.False((await ResetAsync(code)).Success);
    }

    [Fact]
    public async Task WrongCodes_AreCountedAcrossVerifyAndReset()
    {
        var (code, wrong) = await IssueCodeAsync();
        for (var i = 0; i < 3; i++) await VerifyAsync(wrong);
        for (var i = 0; i < 2; i++) await ResetAsync(wrong);

        Assert.False((await VerifyAsync(code)).Success);
        Assert.False((await ResetAsync(code)).Success);
    }

    [Fact]
    public async Task ResetPassword_FiftyParallelWrongCodes_AllowsOnlyFiveChecks()
    {
        var (code, wrong) = await IssueCodeAsync();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => ResetAsync(wrong))));

        Assert.Equal(5, await AttemptCountAsync());
        Assert.False((await ResetAsync(code)).Success);
    }

    [Fact]
    public async Task CorrectCode_DoesNotUseUpAttempts()
    {
        var (code, wrong) = await IssueCodeAsync();
        for (var i = 0; i < 4; i++) await VerifyAsync(wrong);

        Assert.True((await VerifyAsync(code)).Success);
        Assert.False((await ResetAsync(code, "short")).Success);
        Assert.True((await ResetAsync(code)).Success);
        Assert.False((await ResetAsync(code, "Another123!")).Success); // single use
    }

    [Fact]
    public async Task ForgotPassword_SixthCodeInADay_IsNotSent_AndAnswerIsTheSame()
    {
        await _host.CreateUserAsync(Email);
        AuthResult fifth = null!;
        for (var i = 0; i < 5; i++) fifth = await ForgotAsync();
        var sixth = await ForgotAsync();

        Assert.Equal(5, _host.Mail.Codes.Count);
        Assert.Equal((fifth.Success, fifth.ErrorMessage, fifth.User), (sixth.Success, sixth.ErrorMessage, sixth.User));
        Assert.True((await VerifyAsync(_host.Mail.Codes[^1])).Success); // the refused request leaves the fifth code usable
    }

    [Fact]
    public async Task ForgotPassword_CodesOlderThanADay_DoNotCount()
    {
        await _host.CreateUserAsync(Email);
        for (var i = 0; i < 5; i++) await ForgotAsync();
        await _host.DbAsync(async db =>
        {
            foreach (var otp in await db.PasswordResetOtps.ToListAsync()) otp.CreatedAt = DateTime.UtcNow.AddHours(-25);
            return await db.SaveChangesAsync();
        });

        await ForgotAsync();

        Assert.Equal(6, _host.Mail.Codes.Count);
    }
}
