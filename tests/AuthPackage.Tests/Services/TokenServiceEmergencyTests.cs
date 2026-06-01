using Xunit;
using Zhmdff.Auth;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Zhmdff.Auth.Tests.Services;

public class TokenServiceEmergencyTests
{
    private static string HashKey(string key)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    [Fact]
    public void EmergencyAccessOptions_KeyHashAutoComputed_WhenKeyIsSet()
    {
        var opts = new AuthPackageOptions();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:EmergencyAccess:Enabled"] = "true",
                ["Auth:EmergencyAccess:Key"] = "my-secret-key"
            })
            .Build();

        AuthPackageOptions.BindFromEnvironment(opts, config);

        Assert.NotNull(opts.EmergencyAccess.KeyHash);
        Assert.Equal(HashKey("my-secret-key"), opts.EmergencyAccess.KeyHash);
    }

    [Fact]
    public void EmergencyAccessOptions_ExplicitKeyHash_OverridesAutoComputed()
    {
        var opts = new AuthPackageOptions();
        var explicitHash = HashKey("different-key");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:EmergencyAccess:Enabled"] = "true",
                ["Auth:EmergencyAccess:Key"] = "plain-key",
                ["Auth:EmergencyAccess:KeyHash"] = explicitHash
            })
            .Build();

        AuthPackageOptions.BindFromEnvironment(opts, config);

        // Explicit KeyHash wins (applied after Key auto-hash)
        Assert.Equal(explicitHash, opts.EmergencyAccess.KeyHash);
    }

    [Fact]
    public void EmergencyAccessOptions_NoKey_KeyHashIsNull()
    {
        var opts = new AuthPackageOptions();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        AuthPackageOptions.BindFromEnvironment(opts, config);

        Assert.Null(opts.EmergencyAccess.KeyHash);
    }
}
