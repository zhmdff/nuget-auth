using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Xunit;

namespace Zhmdff.Auth.Tests.Services;

public class OneTimeTicketStoreTests
{
    private sealed record Data(string Value);

    private readonly OneTimeTicketStore _store = new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

    [Fact]
    public async Task Token_ReadsItsDataUntilRemoved_AndOnlyForItsPurpose()
    {
        var token = await _store.CreateAsync("a", new Data("x"), TimeSpan.FromMinutes(1));

        Assert.Equal("x", (await _store.ReadAsync<Data>("a", token))!.Value);
        Assert.Null(await _store.ReadAsync<Data>("b", token));

        await _store.RemoveAsync("a", token);
        Assert.Null(await _store.ReadAsync<Data>("a", token));
    }

    [Fact]
    public async Task Token_StopsWorkingAfterItsLife()
    {
        var token = await _store.CreateAsync("a", new Data("x"), TimeSpan.FromMilliseconds(50));
        await Task.Delay(200);
        Assert.Null(await _store.ReadAsync<Data>("a", token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task MissingOrUnknownToken_ReadsNothing(string? token) => Assert.Null(await _store.ReadAsync<Data>("a", token));
}
