using System.Security.Cryptography;
using System.Text;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

internal static class WebhookSecurityHelper
{
    public static string? GetHeader(IReadOnlyDictionary<string, string> headers, string key)
        => headers.FirstOrDefault(h => h.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;

    public static bool FixedTimeEquals(string expected, string actual)
        => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(actual));

    public static bool VerifyHmacSha256Base64(string rawBody, string secret, string signatureHeader)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody));
        var computed = Convert.ToBase64String(hash);
        return FixedTimeEquals(computed, signatureHeader.Trim());
    }

    public static bool VerifyHmacSha256Hex(string rawBody, string secret, string signatureHeader)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody));
        var computed = Convert.ToHexString(hash).ToLowerInvariant();
        var cleaned = signatureHeader.Trim().Replace("sha256=", string.Empty, StringComparison.OrdinalIgnoreCase);
        return FixedTimeEquals(computed, cleaned.ToLowerInvariant());
    }
}
