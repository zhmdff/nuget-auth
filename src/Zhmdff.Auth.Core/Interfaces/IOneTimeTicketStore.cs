namespace Zhmdff.Auth;

/// <summary>
/// Keeps short-lived server-side data under a random token that the client carries.
/// The default store uses <c>IDistributedCache</c>: with more than one server, register a shared cache such as Redis.
/// </summary>
public interface IOneTimeTicketStore
{
    /// <summary>Stores the data and returns the new token.</summary>
    Task<string> CreateAsync<T>(string purpose, T data, TimeSpan life);
    /// <summary>Replaces the data of an existing token.</summary>
    Task UpdateAsync<T>(string purpose, string token, T data, TimeSpan life);
    /// <summary>Returns null when the token is unknown, expired, used, or was made for another purpose.</summary>
    Task<T?> ReadAsync<T>(string purpose, string? token) where T : class;
    Task RemoveAsync(string purpose, string token);
}
