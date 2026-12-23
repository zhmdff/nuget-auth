using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class ConfirmSocialLinkTests : IDisposable
{
    private const string Email = "link@example.com";
    private readonly SqliteAuthHost _host = new();

    public void Dispose() => _host.Dispose();

    private async Task<string> GetLinkTokenAsync(string email = Email, string providerUserId = "google-1")
    {
        var result = await _host.CallAsync(a => a.SocialLoginAsync(
            new SocialUserInfo { Provider = "Google", ProviderUserId = providerUserId, Email = email }, SqliteAuthHost.Metadata));
        Assert.True(result.LinkRequired);
        return result.LinkToken!;
    }

    private Task<AuthResult> ConfirmAsync(string token, string password = SqliteAuthHost.Password) =>
        _host.CallAsync(a => a.ConfirmSocialLinkAsync(new ConfirmLinkRequest(token, password), SqliteAuthHost.Metadata));

    private Task<int> LinkCountAsync() => _host.DbAsync(db => db.UserSocialAccounts.CountAsync());

    [Fact]
    public async Task WrongPasswords_LockTheAccount_ForLoginToo()
    {
        await _host.CreateUserAsync(Email);
        var token = await GetLinkTokenAsync();
        for (var i = 0; i < 5; i++) Assert.False((await ConfirmAsync(token, "wrong")).Success);

        Assert.NotNull((await ConfirmAsync(token)).LockoutEnd);
        Assert.NotNull((await _host.CallAsync(a => a.LoginAsync(
            new LoginRequest(Email, SqliteAuthHost.Password), SqliteAuthHost.Metadata))).LockoutEnd);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Fact]
    public async Task RefusedAttempts_AreLoggedWithTheUser_ButDoNotReturnThem()
    {
        var user = await _host.CreateUserAsync(Email);
        await _host.DbAsync(async db =>
        {
            db.UserSocialAccounts.Add(new UserSocialAccount { UserId = user.Id, Provider = "Google", ProviderUserId = "linked" });
            return await db.SaveChangesAsync();
        });
        var token = await GetLinkTokenAsync();
        await _host.UpdateUserAsync(user.Id, u => u.LockoutEnd = DateTime.UtcNow.AddMinutes(5));
        var locked = await ConfirmAsync(token);
        await _host.UpdateUserAsync(user.Id, u => u.IsActive = false);
        var inactive = await ConfirmAsync(token);
        _host.DrainAudit();
        var social = await _host.CallAsync(a => a.SocialLoginAsync(
            new SocialUserInfo { Provider = "Google", ProviderUserId = "linked", Email = "relay@example.com" }, SqliteAuthHost.Metadata));

        Assert.All(new[] { locked, inactive, social }, r => { Assert.False(r.Success); Assert.Null(r.User); });
        Assert.Equal(user.Id, Assert.Single(_host.DrainAudit()).UserId);

        await ConfirmAsync(token);
        await _host.UpdateUserAsync(user.Id, u => u.IsActive = true);
        await ConfirmAsync(token);
        Assert.Equal(new Guid?[] { user.Id, user.Id }, _host.DrainAudit().Select(l => l.UserId));
    }

    [Fact]
    public async Task TwoFactorUser_GetsAnMfaToken_AndNoSessionOrUser()
    {
        await _host.CreateUserAsync(Email, u => u.TwoFactorEnabled = true);

        var result = await ConfirmAsync(await GetLinkTokenAsync());

        Assert.True(result.Success);
        Assert.True(result.RequiresTwoFactor);
        Assert.NotNull(result.MfaToken);
        Assert.Null(result.User);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RefreshToken);
        Assert.Equal(1, await LinkCountAsync());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task SuspendedOrDeletedUser_IsRefused(bool isActive, bool isDeleted)
    {
        var user = await _host.CreateUserAsync(Email);
        var token = await GetLinkTokenAsync();
        await _host.UpdateUserAsync(user.Id, u => { u.IsActive = isActive; u.IsDeleted = isDeleted; });

        Assert.False((await ConfirmAsync(token)).Success);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Theory]
    [InlineData("made-up")]
    [InlineData("")]
    [InlineData(null)]
    public async Task WithoutAValidToken_TheCorrectPasswordLinksNothing(string? token)
    {
        await _host.CreateUserAsync(Email);

        Assert.False((await ConfirmAsync(token!)).Success);
        Assert.Equal(0, await LinkCountAsync());
    }

    [Fact]
    public async Task CorrectPassword_LinksAndLogsIn_AndClearsCounter()
    {
        var user = await _host.CreateUserAsync(Email);
        var token = await GetLinkTokenAsync();
        var wrong = await ConfirmAsync(token, "wrong");
        Assert.Null(wrong.User);

        var result = await ConfirmAsync(token);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.AccessToken);
        Assert.Equal(1, await LinkCountAsync());
        Assert.Equal(0, (await _host.GetUserAsync(user.Id)).FailedLoginAttempts);
    }

    [Fact]
    public async Task Token_WorksOnce()
    {
        await _host.CreateUserAsync(Email);
        var token = await GetLinkTokenAsync();
        Assert.True((await ConfirmAsync(token)).Success);

        Assert.False((await ConfirmAsync(token)).Success);
    }

    [Fact]
    public async Task Token_LinksOnlyTheAccountItWasMadeFor()
    {
        var owner = await _host.CreateUserAsync(Email);
        await _host.CreateUserAsync("other@example.com", u => u.PasswordHash = BCrypt.Net.BCrypt.HashPassword("Other-Password1", 4));
        var token = await GetLinkTokenAsync();

        Assert.False((await ConfirmAsync(token, "Other-Password1")).Success);
        Assert.True((await ConfirmAsync(token)).Success);

        Assert.Equal(owner.Id, await _host.DbAsync(db => db.UserSocialAccounts.Select(s => s.UserId).SingleAsync()));
    }

    [Fact]
    public async Task AuditLog_DoesNotKeepTheProviderUserId()
    {
        await _host.CreateUserAsync(Email);
        await ConfirmAsync(await GetLinkTokenAsync(providerUserId: "secret-provider-id"));

        // Batch logging is on, so rows are still in the channel; both places must be clean.
        Assert.DoesNotContain(_host.DrainAudit(), l => l.AdditionalData?.Contains("secret-provider-id") == true);
    }
}
