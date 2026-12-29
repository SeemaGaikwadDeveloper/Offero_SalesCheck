using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Offero.Application.Common;

public static class EnumParsing
{
    /// <summary>
    /// Parses API enum values case-insensitively and tolerates "mid-season" / "mid_season".
    /// Numeric strings are rejected so clients cannot depend on internal values.
    /// </summary>
    public static bool TryParse<TEnum>([NotNullWhen(true)] string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var cleaned = value.Replace("-", string.Empty, StringComparison.Ordinal)
                           .Replace("_", string.Empty, StringComparison.Ordinal)
                           .Trim();
        if (cleaned.Length == 0 || char.IsDigit(cleaned[0]))
        {
            return false;
        }

        return Enum.TryParse(cleaned, ignoreCase: true, out result) && Enum.IsDefined(result);
    }

    /// <summary>The wire name used in JSON and query strings, e.g. MidSeason → "midSeason".</summary>
    public static string ToApiName<TEnum>(TEnum value) where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
