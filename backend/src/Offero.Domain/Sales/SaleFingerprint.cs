using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Offero.Domain.Sales;

/// <summary>
/// Stable hash of a sale's identifying fields, used for exact duplicate detection.
/// Same retailer + same normalised title + same type + same start day ⇒ same fingerprint.
/// </summary>
public static class SaleFingerprint
{
    public static string Compute(string retailerSlug, string title, SaleType saleType, DateTimeOffset startsAt)
    {
        var key = string.Join('|',
            retailerSlug.Trim().ToLowerInvariant(),
            Normalise(title),
            ((int)saleType).ToString(CultureInfo.InvariantCulture),
            startsAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    /// <summary>Lower-case, letters and digits only, single spaces.</summary>
    public static string Normalise(string text)
    {
        var builder = new StringBuilder(text.Length);
        var lastWasSpace = true;
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }
        return builder.ToString().TrimEnd();
    }
}
