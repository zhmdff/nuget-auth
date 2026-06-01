using Xunit;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text.Json;

namespace Zhmdff.Auth.Tests.Services;

public class OAuthStateTests
{
    private static IDistributedCache CreateCache()
    {
        var opts = Options.Create(new MemoryDistributedCacheOptions());
        return new MemoryDistributedCache(opts);
    }

    [Fact]
    public async Task StoreAndRetrieveOAuthState_Works()
    {
        var cache = CreateCache();
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var returnUrl = "/dashboard";

        var entry = JsonSerializer.Serialize(new { returnUrl, createdAt = DateTime.UtcNow });
        await cache.SetStringAsync($"oauth:state:{state}", entry,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

        var retrieved = await cache.GetStringAsync($"oauth:state:{state}");
        Assert.NotNull(retrieved);

        var parsed = JsonSerializer.Deserialize<JsonElement>(retrieved!);
        Assert.Equal(returnUrl, parsed.GetProperty("returnUrl").GetString());
    }

    [Fact]
    public async Task RemoveOAuthState_PreventsReuse()
    {
        var cache = CreateCache();
        var state = "unique-state-123";

        await cache.SetStringAsync($"oauth:state:{state}", "{}",
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

        await cache.RemoveAsync($"oauth:state:{state}");

        var retrieved = await cache.GetStringAsync($"oauth:state:{state}");
        Assert.Null(retrieved);
    }

    [Fact]
    public async Task MissingState_ReturnsNull()
    {
        var cache = CreateCache();
        var result = await cache.GetStringAsync("oauth:state:nonexistent");
        Assert.Null(result);
    }
}
