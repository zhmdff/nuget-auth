using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace Zhmdff.Auth;

public class OneTimeTicketStore : IOneTimeTicketStore
{
    private readonly IDistributedCache _cache;

    public OneTimeTicketStore(IDistributedCache cache) => _cache = cache;

    public async Task<string> CreateAsync<T>(string purpose, T data, TimeSpan life)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await UpdateAsync(purpose, token, data, life);
        return token;
    }

    public Task UpdateAsync<T>(string purpose, string token, T data, TimeSpan life) =>
        _cache.SetStringAsync(Key(purpose, token), JsonSerializer.Serialize(data),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = life });

    public async Task<T?> ReadAsync<T>(string purpose, string? token) where T : class
    {
        if (string.IsNullOrEmpty(token)) return null;
        var json = await _cache.GetStringAsync(Key(purpose, token));
        return json == null ? null : JsonSerializer.Deserialize<T>(json);
    }

    public Task RemoveAsync(string purpose, string token) => _cache.RemoveAsync(Key(purpose, token));

    // Hashed, so reading the cache does not reveal usable tokens.
    private static string Key(string purpose, string token) =>
        $"auth:{purpose}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)))}";
}

internal sealed record SocialLinkTicket(Guid UserId, SocialUserInfo Social)
{
    public const string Purpose = "link";
    public static readonly TimeSpan Life = TimeSpan.FromMinutes(10);
}

internal sealed record MfaTicket(Guid UserId, DateTime ExpiresAt, int WrongCodes = 0)
{
    public const string Purpose = "mfa";
    public const int MaxWrongCodes = 5;
    public static readonly TimeSpan Life = TimeSpan.FromMinutes(5);
}
