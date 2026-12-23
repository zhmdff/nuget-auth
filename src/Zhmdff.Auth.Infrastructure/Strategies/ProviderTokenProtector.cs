using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Zhmdff.Auth;

/// <summary>Encrypts provider refresh tokens for the database (AES-256-GCM, stored as nonce + tag + data).</summary>
public class ProviderTokenProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[]? _key;

    public ProviderTokenProtector(IOptions<AuthPackageOptions> options)
    {
        var key = options.Value.OAuth.TokenEncryptionKey;
        _key = string.IsNullOrWhiteSpace(key) ? null : Convert.FromBase64String(key);
    }

    public static bool IsValidKey(string key)
    {
        var bytes = new byte[33];
        return Convert.TryFromBase64String(key, bytes, out var length) && length == 32;
    }

    /// <summary>Null when there is no value or no key: a token is never stored unencrypted.</summary>
    public string? Protect(string? value)
    {
        if (_key == null || string.IsNullOrEmpty(value)) return null;

        var data = Encoding.UTF8.GetBytes(value);
        var result = new byte[NonceSize + TagSize + data.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = CreateAes(_key);
        aes.Encrypt(nonce, data, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize));
        return Convert.ToBase64String(result);
    }

    /// <summary>Throws when the value was encrypted with another key or was changed.</summary>
    public string Unprotect(string value)
    {
        if (_key == null) throw new InvalidOperationException("AUTH_TOKEN_ENCRYPTION_KEY is not set.");

        var bytes = Convert.FromBase64String(value);
        var data = new byte[bytes.Length - NonceSize - TagSize];
        using var aes = CreateAes(_key);
        aes.Decrypt(bytes.AsSpan(0, NonceSize), bytes.AsSpan(NonceSize + TagSize), bytes.AsSpan(NonceSize, TagSize), data);
        return Encoding.UTF8.GetString(data);
    }

#if NET8_0_OR_GREATER
    private static AesGcm CreateAes(byte[] key) => new(key, TagSize);
#else
    private static AesGcm CreateAes(byte[] key) => new(key);
#endif
}
