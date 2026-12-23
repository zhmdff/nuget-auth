using Microsoft.Extensions.Options;
using Xunit;

namespace Zhmdff.Auth.Tests.Strategies;

public class AppleAndProtectorTests
{
    private static ProviderTokenProtector Protector(string? key) =>
        new(Options.Create(new AuthPackageOptions { OAuth = new OAuthOptions { TokenEncryptionKey = key } }));

    private static string Key(byte fill) => Convert.ToBase64String(Enumerable.Repeat(fill, 32).ToArray());

    [Fact]
    public void Protect_RoundTrips_AndNeverRepeats()
    {
        var protector = Protector(Key(1));
        var first = protector.Protect("token")!;
        Assert.NotEqual(first, protector.Protect("token"));
        Assert.Equal("token", protector.Unprotect(first));
    }

    [Fact]
    public void Unprotect_RefusesAnotherKeyOrAChangedValue()
    {
        var value = Protector(Key(1)).Protect("token")!;
        Assert.ThrowsAny<Exception>(() => Protector(Key(2)).Unprotect(value));
        var bytes = Convert.FromBase64String(value);
        bytes[^1] ^= 1;
        Assert.ThrowsAny<Exception>(() => Protector(Key(1)).Unprotect(Convert.ToBase64String(bytes)));
    }

    [Fact]
    public void Protect_WithoutAKey_StoresNothing() => Assert.Null(Protector(null).Protect("token"));

    [Theory]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", true)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA==", false)]
    [InlineData("not base64", false)]
    public void IsValidKey_Needs32Bytes(string key, bool expected) => Assert.Equal(expected, ProviderTokenProtector.IsValidKey(key));

    [Fact]
    public async Task AppleClient_CanTalkToAppleTwice_WithTheWebClientId()
    {
        var fake = new SocialProviderFake();
        var options = new AuthPackageOptions();
        fake.Configure(options);
        var wrapped = Options.Create(options);
        var client = new AppleTokenClient(wrapped, fake, new ProviderTokenProtector(wrapped));
        var provider = new AppleAuthProvider(wrapped, client);

        var user = await provider.ExchangeCodeAsync("c1");
        await provider.ExchangeCodeAsync("c2"); // the signing key of the first call is disposed by now
        await client.RevokeAsync(user.ProtectedRefreshToken!, user.ClientId!);

        Assert.Equal(("apple-1", "apple@example.com", true), (user.ProviderUserId, user.Email, user.EmailVerified));
        Assert.Equal("com.example.web", user.ClientId);
        Assert.Equal("https://api.test/auth/apple/callback", fake.AppleRequests[0].Form["redirect_uri"]);
        Assert.Equal("/auth/revoke", fake.AppleRequests[2].Path);
        Assert.Equal("refresh-c1", fake.AppleRequests[2].Form["token"]);
    }
}
