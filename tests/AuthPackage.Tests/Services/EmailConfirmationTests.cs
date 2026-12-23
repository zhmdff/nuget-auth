using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class EmailConfirmationTests : IDisposable
{
    private const string Email = "new@example.com";
    private readonly SqliteAuthHost _host = new(o => o.EmailConfirmation.Enabled = true);

    public void Dispose() => _host.Dispose();

    private static Task<AuthResult> RegisterAsync(SqliteAuthHost host) =>
        host.CallAsync(a => a.RegisterAsync(new RegisterRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata));

    private Task<AuthResult> SendAsync(Guid id) => _host.CallAsync(a => a.SendEmailConfirmationCodeAsync(id, SqliteAuthHost.Metadata));
    private Task<AuthResult> ConfirmAsync(Guid id, string code) => _host.CallAsync(a => a.ConfirmEmailAsync(id, code, SqliteAuthHost.Metadata));
    private Task<AuthResult> ForgotAsync() => _host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), SqliteAuthHost.Metadata));
    private Task<AuthResult> ResetAsync(string code) =>
        _host.CallAsync(a => a.ResetPasswordAsync(new ResetPasswordRequest(Email, code, "NewPassword123!"), SqliteAuthHost.Metadata));

    private static string Wrong(string code) => code == "000000" ? "111111" : "000000";

    private static string EmailConfirmedClaim(string accessToken) =>
        new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.Single(c => c.Type == "email_confirmed").Value;

    [Fact]
    public async Task CodeFromRegistration_ConfirmsTheEmail_AndTheNextTokenSaysSo()
    {
        var registered = await RegisterAsync(_host);
        Assert.Equal("false", EmailConfirmedClaim(registered.AccessToken!));

        var confirmed = await ConfirmAsync(registered.User!.Id, Assert.Single(_host.Mail.Codes));

        Assert.True(confirmed.Success, confirmed.ErrorMessage);
        Assert.True((await _host.GetUserAsync(registered.User.Id)).EmailConfirmed);
        var refreshed = await _host.CallAsync(a => a.RefreshTokenAsync(registered.RefreshToken!, SqliteAuthHost.Metadata));
        Assert.Equal("true", EmailConfirmedClaim(refreshed.AccessToken!));
    }

    [Fact]
    public async Task ConfirmationCode_CannotResetThePassword_AndAResetCodeCannotConfirm()
    {
        var id = (await RegisterAsync(_host)).User!.Id;
        var confirmationCode = _host.Mail.Codes.Single();
        Assert.False((await ResetAsync(confirmationCode)).Success); // no reset code exists

        await ForgotAsync();
        var resetCode = _host.Mail.Codes.Last();
        if (resetCode == confirmationCode) return; // one in a million: the test proves nothing then

        Assert.False((await ResetAsync(confirmationCode)).Success);
        Assert.False((await ConfirmAsync(id, resetCode)).Success);
        // Asking for one kind of code leaves the other kind usable.
        Assert.True((await ConfirmAsync(id, confirmationCode)).Success);
        Assert.True((await ResetAsync(resetCode)).Success);
    }

    [Fact]
    public async Task Registration_WorksWhenTheMailServerIsDown()
    {
        _host.Mail.IsDown = true;

        var result = await RegisterAsync(_host);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.RefreshToken);
        Assert.False((await SendAsync(result.User!.Id)).Success);
        _host.Mail.IsDown = false;
        Assert.True((await SendAsync(result.User.Id)).Success);
    }

    [Fact]
    public async Task FiveWrongCodes_RefuseTheCorrectOne()
    {
        var id = (await RegisterAsync(_host)).User!.Id;
        var code = _host.Mail.Codes.Single();
        for (var i = 0; i < 5; i++) Assert.False((await ConfirmAsync(id, Wrong(code))).Success);

        Assert.False((await ConfirmAsync(id, code)).Success);
        Assert.False((await _host.GetUserAsync(id)).EmailConfirmed);
    }

    [Fact]
    public async Task Code_DoesNotConfirmAnEmailChangedAfterwards()
    {
        var id = (await RegisterAsync(_host)).User!.Id;
        await _host.UpdateUserAsync(id, u => { u.Email = "victim@example.com"; u.NormalizedEmail = "VICTIM@EXAMPLE.COM"; });

        Assert.False((await ConfirmAsync(id, _host.Mail.Codes.Single())).Success);
    }

    [Fact]
    public async Task SixthCodeInADay_AndAConfirmedEmail_SendNothing()
    {
        var id = (await RegisterAsync(_host)).User!.Id;
        for (var i = 0; i < 4; i++) Assert.True((await SendAsync(id)).Success);
        Assert.False((await SendAsync(id)).Success);
        Assert.Equal(5, _host.Mail.Codes.Count);

        await ConfirmAsync(id, _host.Mail.Codes[^1]);
        Assert.False((await SendAsync(id)).Success);
        Assert.Equal(5, _host.Mail.Codes.Count);
    }

    [Fact]
    public async Task WhenOff_NothingIsSentOrConfirmed()
    {
        using var host = new SqliteAuthHost();
        var id = (await RegisterAsync(host)).User!.Id;

        Assert.Empty(host.Mail.Codes);
        Assert.False((await host.CallAsync(a => a.SendEmailConfirmationCodeAsync(id, SqliteAuthHost.Metadata))).Success);
    }

    [Fact]
    public async Task Cooldown_HoldsBackASecondCode()
    {
        using var host = new SqliteAuthHost(o => { o.EmailConfirmation.Enabled = true; o.PasswordReset.ResendCooldownSeconds = 60; });
        var id = (await RegisterAsync(host)).User!.Id;

        Assert.False((await host.CallAsync(a => a.SendEmailConfirmationCodeAsync(id, SqliteAuthHost.Metadata))).Success);
        Assert.True((await host.CallAsync(a => a.ConfirmEmailAsync(id, host.Mail.Codes.Single(), SqliteAuthHost.Metadata))).Success);
    }

    private sealed class AzerbaijaniTemplates : IAuthEmailTemplates
    {
        public AuthEmail PasswordReset(BaseAuthUser user, string code, int expiryMinutes) => new("Şifrə kodu", $"<b>{code}</b>");
        public AuthEmail EmailConfirmation(BaseAuthUser user, string code, int expiryMinutes) => new("Təsdiq kodu", $"<b>{code}</b>");
    }

    [Fact]
    public async Task OwnTemplates_ReplaceTheEnglishText()
    {
        using var host = new SqliteAuthHost(o => o.EmailConfirmation.Enabled = true, s => s.AddScoped<IAuthEmailTemplates, AzerbaijaniTemplates>());
        await RegisterAsync(host);
        await host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), SqliteAuthHost.Metadata));

        Assert.Equal(new[] { "Təsdiq kodu", "Şifrə kodu" }, host.Mail.Subjects);
    }
}
