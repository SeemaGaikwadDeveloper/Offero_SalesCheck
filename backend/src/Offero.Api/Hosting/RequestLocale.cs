using Microsoft.Net.Http.Headers;
using Offero.Domain.Common;

namespace Offero.Api.Hosting;

internal static class RequestLocale
{
    /// <summary>Best supported language from Accept-Language (de/en), defaulting to German.</summary>
    public static string From(HttpContext context)
    {
        var header = context.Request.Headers.AcceptLanguage.ToString();
        if (string.IsNullOrWhiteSpace(header)
            || !StringWithQualityHeaderValue.TryParseList(header.Split(','), out var values))
        {
            return Locales.Default;
        }

        foreach (var value in values.OrderByDescending(v => v.Quality ?? 1))
        {
            var language = value.Value.Value?.Split('-')[0];
            if (Locales.IsSupported(language))
            {
                return language!.ToLowerInvariant();
            }
        }

        return Locales.Default;
    }
}
