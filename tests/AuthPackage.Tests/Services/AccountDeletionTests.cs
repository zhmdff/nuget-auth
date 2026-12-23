using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public sealed class AccountDeletionTests : IDisposable
{
    private const string Email = "ay.tac@example.com";
    private const string Phone = "+994501234567";
    private const string Name = "Ay Tac";
    private const string Ip = "203.0.113.77";
    private static readonly RequestMetadata FromPhone = new(Ip, "Phone-Agent");

    private sealed class RecordingEvents : DefaultAuthEventHandler, IAuthEventHandler
    {
        public List<Guid> Deleted { get; } = new();
        public bool Fail { get; set; }
        public RecordingEvents() : base(Microsoft.Extensions.Logging.Abstractions.NullLogger<DefaultAuthEventHandler>.Instance) { }
        Task IAuthEventHandler.OnUserDeletedAsync(BaseAuthUser user)
        {
            Deleted.Add(user.Id);
            return Fail ? throw new InvalidOperationException("app error") : Task.CompletedTask;
        }
    }

    private readonly SocialProviderFake _fake = new();
    private readonly RecordingEvents _events = new();
    private readonly SqliteAuthHost _host;

    public AccountDeletionTests() => _host = new SqliteAuthHost(
        o => { _fake.Configure(o); o.EmailConfirmation.Enabled = true; o.DeviceTrust.Enabled = true; o.Password.RequireDigit = true; },
        s => { _fake.Register(s); s.AddSingleton<IAuthEventHandler>(_events); });

    public void Dispose() => _host.Dispose();

    private Task<AuthResult> DeleteAsync(Guid id, AccountDeletionProof proof) => _host.CallAsync(a => a.DeleteAccountAsync(id, proof, FromPhone));
    private static AccountDeletionProof Password(string password = SqliteAuthHost.Password) => new(Password: password);
    private Task<AuthResult> LoginAsync(string password = SqliteAuthHost.Password, string identifier = Email) =>
        _host.CallAsync(a => a.LoginAsync(new LoginRequest(identifier, password, true), FromPhone));
    private Task<AuthResult> RegisterAsync() =>
        _host.CallAsync(a => a.RegisterAsync(new RegisterRequest(Email, SqliteAuthHost.Password, Name, Email, Phone, "aytac"), FromPhone));

    private Task<AuthResult> GoogleAsync(string sub = "google-1") => _host.CallAsync(a => a.SocialLoginAsync(
        new SocialUserInfo { Provider = "Google", ProviderUserId = sub, Email = Email, EmailVerified = true }, FromPhone));

    /// <summary>Every text value in every table.</summary>
    private Task<List<string>> DumpAsync() => _host.DbAsync(async db =>
    {
        var values = new List<string>();
        await db.Database.OpenConnectionAsync();
        foreach (var table in db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Distinct())
        {
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT * FROM \"{table}\"";
            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                for (var i = 0; i < reader.FieldCount; i++)
                    if (reader.GetValue(i) is string text) values.Add($"{table}.{reader.GetName(i)}={text}");
        }
        return values;
    });

    private static readonly string[] PersonalData = { "ay.tac", "994501234567", "0501234567", Name, "aytac", Ip, "Phone-Agent" };

    private async Task AssertNothingPersonalIsLeftAsync()
    {
        var dump = await DumpAsync();
        foreach (var secret in PersonalData)
            Assert.DoesNotContain(dump, v => v.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(true)]  // audit entries already stored
    [InlineData(false)] // audit entries still waiting in memory
    public async Task Deletion_LeavesNoPersonalDataInAnyTable(bool flushFirst)
    {
        var id = (await RegisterAsync()).User!.Id;
        await LoginAsync();
        await LoginAsync("wrong");
        await LoginAsync("wrong", "+994 50 123-45-67"); // typed differently from the stored number
        var ended = await LoginAsync();
        await _host.CallAsync(async a => { await a.LogoutAsync(ended.RefreshToken!); return 0; });
        await _host.CallAsync(a => a.ForgetDeviceTrustTokenAsync(ended.DeviceToken!).ContinueWith(_ => 0));
        Assert.Null((await _host.CallAsync(a => a.RefreshTokenAsync(ended.RefreshToken!, FromPhone))).User);
        Assert.Null((await _host.CallAsync(a => a.RedeemDeviceTrustTokenAsync(ended.DeviceToken!, FromPhone))).User);
        await _host.CallAsync(a => a.ForgotPasswordAsync(new ForgotPasswordRequest(Email), FromPhone));
        await _host.CallAsync(a => a.ResetPasswordAsync(new ResetPasswordRequest("+994 50 123-45-67", _host.Mail.Codes[^1], "weakpassword"), FromPhone));
        await _host.UpdateUserAsync(id, u => { u.TwoFactorEnabled = true; u.TwoFactorSecret = "JBSWY3DPEHPK3PXP"; });
        var mfaToken = (await LoginAsync()).MfaToken!;
        await _host.UpdateUserAsync(id, u => u.IsActive = false);
        await _host.CallAsync(a => a.VerifyTwoFactorAsync(mfaToken, "000000", FromPhone));
        await _host.UpdateUserAsync(id, u => u.IsActive = true);
        await _host.DbAsync(async db =>
        {
            db.AuditLogs.Add(new AuditLog { ActionType = "Login", Identifier = " Ay.Tac@Example.com ", IPAddress = Ip }); // by an older version, without the user ID
            db.UserRoles.Add(new UserRole { UserId = id, Role = new Role { Name = "Moderator", NormalizedName = "MODERATOR" } });
            return await db.SaveChangesAsync();
        });
        if (flushFirst)
        {
            await _host.FlushAuditAsync();
            Assert.Contains(await DumpAsync(), v => v.Contains(Ip)); // the dump does see personal data
        }

        var result = await DeleteAsync(id, Password());
        await _host.FlushAuditAsync();

        Assert.True(result.Success, result.ErrorMessage);
        await AssertNothingPersonalIsLeftAsync();
        var user = await _host.GetUserAsync(id);
        Assert.True(user.IsDeleted);
        Assert.False(user.IsActive);
        Assert.Equal(0, await _host.DbAsync(db => db.UserRoles.CountAsync()));
        Assert.Equal(id, Assert.Single(_events.Deleted));
    }

    [Fact]
    public async Task OtherUsers_KeepTheirDataAndLogs()
    {
        var other = await _host.CreateUserAsync("other@example.com");
        await LoginAsync(identifier: "other@example.com");
        await _host.FlushAuditAsync();
        var id = (await RegisterAsync()).User!.Id;

        await DeleteAsync(id, Password());

        Assert.Equal("other@example.com", (await _host.GetUserAsync(other.Id)).Email);
        Assert.True(await _host.DbAsync(db => db.AuditLogs.AnyAsync(l => l.UserId == other.Id && l.IPAddress == Ip)));
        Assert.True((await LoginAsync(identifier: "other@example.com")).Success);
    }

    [Fact]
    public async Task SameEmailPhoneAndGoogleAccount_CanRegisterAgain_AndKeepTheirOwnLogs()
    {
        var first = (await RegisterAsync()).User!.Id;
        await _host.CallAsync(a => a.LinkSocialAccountAsync(first, new SocialUserInfo { Provider = "Google", ProviderUserId = "google-1" }, FromPhone));
        await DeleteAsync(first, Password());

        var second = await RegisterAsync();
        Assert.True(second.Success, second.ErrorMessage);
        Assert.NotEqual(first, second.User!.Id);
        await _host.FlushAuditAsync();
        Assert.True(await _host.DbAsync(db => db.AuditLogs.AnyAsync(l => l.UserId == second.User.Id && l.IPAddress == Ip)));

        await DeleteAsync(second.User.Id, Password());
        var viaGoogle = await GoogleAsync();
        Assert.True(viaGoogle.Success, viaGoogle.ErrorMessage);
        Assert.NotEqual(first, viaGoogle.User!.Id);
    }

    [Fact]
    public async Task EverySessionEnds_AndTheOldLoginStopsWorking()
    {
        var id = (await RegisterAsync()).User!.Id;
        var session = await LoginAsync();

        await DeleteAsync(id, Password());

        Assert.False((await LoginAsync()).Success);
        Assert.False((await _host.CallAsync(a => a.RefreshTokenAsync(session.RefreshToken!, FromPhone))).Success);
        Assert.False((await _host.CallAsync(a => a.RedeemDeviceTrustTokenAsync(session.DeviceToken!, FromPhone))).Success);
    }

    [Fact]
    public async Task AccessTokenThatIsStillValid_CannotWriteToTheDeletedAccount()
    {
        var id = (await RegisterAsync()).User!.Id;
        await DeleteAsync(id, Password());
        await _host.FlushAuditAsync();

        Assert.False((await _host.CallAsync(a => a.UpdateProfileAsync(id, new UpdateProfileRequest(Name, null, Phone), SqliteAuthHost.Metadata))).Success);
        Assert.False((await _host.CallAsync(a => a.LinkSocialAccountAsync(id, new SocialUserInfo { Provider = "Google", ProviderUserId = "g" }, SqliteAuthHost.Metadata))).Success);
        Assert.False((await _host.CallAsync(a => a.ChangePasswordAsync(id, SqliteAuthHost.Password, "Another123!", SqliteAuthHost.Metadata))).Success);
        Assert.False((await _host.CallAsync(a => a.SetupTwoFactorAsync(id, SqliteAuthHost.Metadata))).Success);
        Assert.False((await _host.CallAsync(a => a.SendEmailConfirmationCodeAsync(id, SqliteAuthHost.Metadata))).Success);
        Assert.False((await DeleteAsync(id, Password())).Success);
        await AssertNothingPersonalIsLeftAsync();
    }

    [Fact]
    public async Task WrongPassword_IsRefused_AndLocksTheAccount()
    {
        var id = (await RegisterAsync()).User!.Id;
        Assert.False((await DeleteAsync(id, new AccountDeletionProof())).Success);
        for (var i = 0; i < 5; i++) Assert.False((await DeleteAsync(id, Password("wrong"))).Success);

        Assert.NotNull((await DeleteAsync(id, Password())).LockoutEnd);
        Assert.False((await _host.GetUserAsync(id)).IsDeleted);
        Assert.Empty(_events.Deleted);
    }

    [Fact]
    public async Task GoogleTokenDoesNotReplaceThePassword()
    {
        var id = (await RegisterAsync()).User!.Id;
        await _host.CallAsync(a => a.LinkSocialAccountAsync(id, new SocialUserInfo { Provider = "Google", ProviderUserId = "google-1" }, FromPhone));
        Assert.False((await DeleteAsync(id, new AccountDeletionProof(GoogleIdToken: SocialProviderFake.GoogleToken()))).Success);
    }

    [Fact]
    public async Task UserWithoutAPassword_ProvesItWithTheirOwnGoogleAccount()
    {
        var id = (await GoogleAsync()).User!.Id;

        Assert.False((await DeleteAsync(id, Password("anything"))).Success);
        Assert.False((await DeleteAsync(id, new AccountDeletionProof(GoogleIdToken: SocialProviderFake.GoogleToken(sub: "someone-else")))).Success);
        Assert.False((await _host.GetUserAsync(id)).IsDeleted);

        Assert.True((await DeleteAsync(id, new AccountDeletionProof(GoogleIdToken: SocialProviderFake.GoogleToken()))).Success);
    }

    private async Task<Guid> CreateAppleUserAsync()
    {
        var social = await VerifyAppleAsync("c1");
        return (await _host.CallAsync(a => a.SocialLoginAsync(social!, FromPhone))).User!.Id;
    }

    private async Task<AppleTokenRequest> AppleRequestAsync(string code)
    {
        var nonce = await _host.ServiceAsync<ISocialTokenVerifier, string>(v => v.CreateNonceAsync());
        return new AppleTokenRequest(_fake.AppleToken(nonce), code, nonce);
    }

    private async Task<SocialUserInfo?> VerifyAppleAsync(string code)
    {
        var request = await AppleRequestAsync(code);
        return await _host.ServiceAsync<ISocialTokenVerifier, SocialUserInfo?>(v => v.VerifyAppleAsync(request));
    }

    [Fact]
    public async Task AppleUser_IsRevokedAtApple_WithTheNewestToken()
    {
        var id = await CreateAppleUserAsync();

        var result = await DeleteAsync(id, new AccountDeletionProof(Apple: await AppleRequestAsync("c2")));

        Assert.True(result.Success, result.ErrorMessage);
        var revoke = Assert.Single(_fake.AppleRequests, r => r.Path == "/auth/revoke").Form;
        Assert.Equal("refresh-c2", revoke["token"]);
        Assert.Equal("refresh_token", revoke["token_type_hint"]);
        Assert.Equal(SocialProviderFake.BundleId, revoke["client_id"]);
    }

    [Fact]
    public async Task AccountIsDeleted_EvenWhenAppleOrTheAppFails()
    {
        var id = await CreateAppleUserAsync();
        await _host.UpdateUserAsync(id, u => u.PasswordHash = BCrypt.Net.BCrypt.HashPassword(SqliteAuthHost.Password, 4));
        _fake.AppleIsDown = true;
        _events.Fail = true;

        var result = await DeleteAsync(id, Password());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True((await _host.GetUserAsync(id)).IsDeleted);
        Assert.Equal(id, Assert.Single(_events.Deleted));
    }
}
