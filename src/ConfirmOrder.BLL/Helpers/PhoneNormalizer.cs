using System.Text.RegularExpressions;

namespace ConfirmOrder.BLL.Helpers;

public static partial class PhoneNormalizer
{
    [GeneratedRegex(@"[^\d+]")]
    private static partial Regex NonDigitOrPlusRegex();

    /// <summary>
    /// Normalizes phone numbers to E.164 format (defaults to Egypt +20 for local 01xxxxxxxxx numbers).
    /// </summary>
    public static string Normalize(string rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
            return string.Empty;

        var cleaned = NonDigitOrPlusRegex().Replace(rawPhone.Trim(), string.Empty);

        if (cleaned.StartsWith("00"))
            cleaned = "+" + cleaned[2..];
        else if (cleaned.StartsWith("01") && cleaned.Length == 11)
            cleaned = "+20" + cleaned[1..];
        else if (cleaned.StartsWith("20") && cleaned.Length == 12)
            cleaned = "+" + cleaned;
        else if (!cleaned.StartsWith('+'))
            cleaned = "+" + cleaned;

        return cleaned;
    }
}
