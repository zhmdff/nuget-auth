using System.Security.Cryptography;
using System.Text;

namespace Zhmdff.Auth;

public static class OtpHelper
{
    public static string GenerateOtp(int length = 6)
    {
        const string chars = "0123456789";
        var data = new byte[length];
        using (var crypto = RandomNumberGenerator.Create()) crypto.GetBytes(data);
        var result = new StringBuilder(length);
        foreach (byte b in data) result.Append(chars[b % chars.Length]);
        return result.ToString();
    }

    public static string HashOtp(string otp, string salt)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(salt));
        var bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(otp));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}