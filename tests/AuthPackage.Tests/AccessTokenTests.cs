using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Zhmdff.Auth.Tests;

public class AccessTokenTests
{
    private const string Email = "user@example.com";

    private static async Task<HttpResponseMessage> SendAsync(HttpAuthHost host, HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body ?? new { }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await host.Client.SendAsync(request);
    }

    private static async Task<string> LoginAsync(HttpAuthHost host, string email = Email)
    {
        var response = await host.Client.PostAsJsonAsync("/auth/login", new { Identifier = email, SqliteAuthHost.Password });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("AccessToken").GetString()!;
    }

    private static Task<int> ChangeAsync(HttpAuthHost host, Guid id, Action<ZhmdffAuthUser> change) => host.DbAsync(async db =>
    {
        change(await db.Users.SingleAsync(u => u.Id == id));
        return await db.SaveChangesAsync();
    });

    [Theory]
    [InlineData("deleted")]
    [InlineData("deactivated")]
    [InlineData("row removed")]
    public async Task Token_StopsWorkingAtOnce_WhenTheAccountIsGone(string how)
    {
        await using var host = new HttpAuthHost();
        var user = await host.CreateUserAsync(Email);
        await host.CreateUserAsync("other@example.com");
        var token = await LoginAsync(host);
        var otherToken = await LoginAsync(host, "other@example.com");
        var profile = new { FullName = "New Name" };
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Put, "/auth/profile", token, profile)).StatusCode);

        if (how == "row removed")
            await host.DbAsync(async db => { db.Users.Remove(await db.Users.SingleAsync(u => u.Id == user.Id)); return await db.SaveChangesAsync(); });
        else
            await ChangeAsync(host, user.Id, u => { if (how == "deleted") u.IsDeleted = true; else u.IsActive = false; });

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(host, HttpMethod.Put, "/auth/profile", token, profile)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Put, "/auth/profile", otherToken, profile)).StatusCode);
    }

    [Fact]
    public async Task AppsOwnTokenEvent_StillRuns_AndDoesNotReplaceTheCheck()
    {
        var calls = 0;
        await using var host = new HttpAuthHost(services: s => s.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme,
            o => o.Events = new JwtBearerEvents { OnTokenValidated = _ => { calls++; return Task.CompletedTask; } }));
        var user = await host.CreateUserAsync(Email);
        var token = await LoginAsync(host);

        await SendAsync(host, HttpMethod.Put, "/auth/profile", token);
        Assert.Equal(1, calls);

        await ChangeAsync(host, user.Id, u => u.IsDeleted = true);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(host, HttpMethod.Put, "/auth/profile", token)).StatusCode);
    }

    [Fact]
    public async Task EmergencyToken_WorksWithoutAUserRow()
    {
        await using var host = new HttpAuthHost(o =>
        {
            o.EmergencyAccess.Enabled = true;
            o.EmergencyAccess.Key = "emergency-key";
            o.EmergencyAccess.AllowedIps = new() { "127.0.0.1" };
            o.EmergencyAccess.KeyHash = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("emergency-key")));
        });
        var token = (await host.CallAsync(a => a.EmergencyLoginAsync("emergency-key", SqliteAuthHost.Metadata))).AccessToken!;

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Get, "/admin/roles", token)).StatusCode);
    }

    private static async Task<(Guid Id, string Token)> CreateAdminAsync(HttpAuthHost host, string role, params string[] permissions)
    {
        var admin = await host.CreateUserAsync($"{role}@example.com");
        await host.DbAsync(async db =>
        {
            var entity = new Role { Name = role, NormalizedName = role.ToUpperInvariant() };
            db.UserRoles.Add(new UserRole { UserId = admin.Id, Role = entity });
            foreach (var name in permissions)
                db.RolePermissions.Add(new RolePermission { Role = entity, Permission = new Permission { Name = name, NormalizedName = name.ToUpperInvariant() } });
            return await db.SaveChangesAsync();
        });
        return (admin.Id, await LoginAsync(host, $"{role}@example.com"));
    }

    private static void TurnOn2Fa(ZhmdffAuthUser user) => (user.TwoFactorEnabled, user.TwoFactorSecret) = (true, "JBSWY3DPEHPK3PXP");

    [Fact]
    public async Task Admin_TurnsOff2Fa_ForAUserWhoLostTheirPhone()
    {
        await using var host = new HttpAuthHost();
        var (_, admin) = await CreateAdminAsync(host, "Support", "Users.Write");
        var user = await host.CreateUserAsync(Email, TurnOn2Fa);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Delete, $"/admin/users/{user.Id}/mfa", admin)).StatusCode);

        var saved = await host.DbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id));
        Assert.False(saved.TwoFactorEnabled);
        Assert.Null(saved.TwoFactorSecret);
        Assert.NotEmpty(await LoginAsync(host));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(host, HttpMethod.Delete, $"/admin/users/{Guid.NewGuid()}/mfa", admin)).StatusCode);
    }

    [Fact]
    public async Task TurningOff2Fa_NeedsThePermission_AndASuperAdminForASuperAdmin()
    {
        await using var host = new HttpAuthHost();
        var (superId, super) = await CreateAdminAsync(host, "SuperAdmin");
        var (_, support) = await CreateAdminAsync(host, "Support", "Users.Write");
        var (_, reader) = await CreateAdminAsync(host, "Reader", "Users.Read");
        var user = await host.CreateUserAsync(Email, TurnOn2Fa);
        await ChangeAsync(host, superId, TurnOn2Fa);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(host, HttpMethod.Delete, $"/admin/users/{user.Id}/mfa", reader)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(host, HttpMethod.Delete, $"/admin/users/{superId}/mfa", support)).StatusCode);
        Assert.Equal(2, await host.DbAsync(db => db.Users.CountAsync(u => u.TwoFactorEnabled)));

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Delete, $"/admin/users/{superId}/mfa", super)).StatusCode);
    }

    [Fact]
    public async Task User_TurnsOff2Fa_WithACode()
    {
        await using var host = new HttpAuthHost();
        var user = await host.CreateUserAsync(Email);
        var token = await LoginAsync(host);
        await ChangeAsync(host, user.Id, TurnOn2Fa);
        var code = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes("JBSWY3DPEHPK3PXP")).ComputeTotp();

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(host, HttpMethod.Post, "/auth/mfa/disable", token, new { Code = "abcdef" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(host, HttpMethod.Post, "/auth/mfa/disable", token, new { Code = code })).StatusCode);
        Assert.NotEmpty(await LoginAsync(host));
    }
}
