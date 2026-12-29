using System.Text.Json;
using System.Text.RegularExpressions;
using Offero.Domain.Sales;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>Settings of one affiliate-feed data source (stored as JSON in data_sources.configuration).</summary>
public sealed record AffiliateFeedConfig(
    string? FilePath,
    string? Url,
    string? UrlSecret,
    string LandingUrl,
    int MinDiscountPct,
    int MinDiscountedProducts,
    SaleType? SaleType,
    SaleChannel Channel,
    string Language,
    string? MerchantName)
{
    public const int DefaultMinDiscountPct = 10;
    public const int DefaultMinDiscountedProducts = 3;

    private static readonly string[] FeedExtensions = [".csv", ".tsv", ".txt", ".gz"];

    public bool IsGzip => (FilePath ?? Url ?? string.Empty).Split('?')[0].EndsWith(".gz", StringComparison.OrdinalIgnoreCase);

    /// <summary>Parses and validates; <paramref name="problems"/> lists everything wrong (config is null then).</summary>
    public static AffiliateFeedConfig? Parse(JsonElement json, out List<string> problems)
    {
        problems = [];
        if (json.ValueKind != JsonValueKind.Object)
        {
            problems.Add("Configuration must be a JSON object.");
            return null;
        }

        var filePath = String(json, "filePath", problems);
        var url = String(json, "url", problems);
        var urlSecret = String(json, "urlSecret", problems);
        var landingUrl = String(json, "landingUrl", problems);
        var merchant = String(json, "merchantName", problems);
        var language = String(json, "language", problems) ?? "de";
        var minPct = Int(json, "minDiscountPct", problems) ?? DefaultMinDiscountPct;
        var minProducts = Int(json, "minDiscountedProducts", problems) ?? DefaultMinDiscountedProducts;

        var sources = new[] { filePath, url, urlSecret }.Count(v => v is not null);
        if (sources != 1)
        {
            problems.Add("Set exactly one of filePath, url or urlSecret.");
        }
        if (filePath is not null && !IsSafeRelativePath(filePath))
        {
            problems.Add("filePath must be a relative path inside the feed folder (no '..', no absolute path) ending in .csv, .tsv, .txt or .gz.");
        }
        if (url is not null && !IsHttpUrl(url, httpsOnly: true))
        {
            problems.Add("url must be an absolute https:// address. Put addresses that contain keys in a secret and use urlSecret.");
        }
        if (urlSecret is not null && !ConfigPatterns.SecretName().IsMatch(urlSecret))
        {
            problems.Add("urlSecret must be a secret name (letters, digits, '_' or '-').");
        }
        if (landingUrl is null || !IsHttpUrl(landingUrl, httpsOnly: false))
        {
            problems.Add("landingUrl is required: the public sale page shoppers can check (http or https).");
        }
        if (minPct is < 1 or > 90)
        {
            problems.Add("minDiscountPct must be between 1 and 90.");
        }
        if (minProducts is < 1 or > 10000)
        {
            problems.Add("minDiscountedProducts must be between 1 and 10000.");
        }
        if (language is not ("de" or "en"))
        {
            problems.Add("language must be de or en.");
        }
        if (merchant is { Length: > 120 })
        {
            problems.Add("merchantName is too long.");
        }

        SaleType? saleType = null;
        if (String(json, "saleType", problems) is { } typeText)
        {
            if (TryParseEnum<SaleType>(typeText, out var parsed)) saleType = parsed;
            else problems.Add("saleType must be seasonal, midSeason, clearance, flash or other.");
        }
        var channel = SaleChannel.Online;
        if (String(json, "channel", problems) is { } channelText && !TryParseEnum(channelText, out channel))
        {
            problems.Add("channel must be online, inStore or both.");
        }

        return problems.Count == 0
            ? new AffiliateFeedConfig(filePath, url, urlSecret, landingUrl!, minPct, minProducts, saleType, channel, language, merchant)
            : null;
    }

    internal static bool IsSafeRelativePath(string path)
    {
        if (path.Length > 260 || Path.IsPathRooted(path) || path.Contains(':') || path.StartsWith('~'))
        {
            return false;
        }
        var segments = path.Split('/', '\\');
        if (segments.Any(s => s is "" or "." or ".."))
        {
            return false;
        }
        return FeedExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsHttpUrl(string value, bool httpsOnly) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (!httpsOnly && uri.Scheme == Uri.UriSchemeHttp));

    private static string? String(JsonElement json, string name, List<string> problems)
    {
        if (!json.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        if (value.ValueKind != JsonValueKind.String)
        {
            problems.Add($"{name} must be text.");
            return null;
        }
        var text = value.GetString()!.Trim();
        return text.Length == 0 ? null : text;
    }

    private static int? Int(JsonElement json, string name, List<string> problems)
    {
        if (!json.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }
        problems.Add($"{name} must be a whole number.");
        return null;
    }

    internal static bool TryParseEnum<TEnum>(string text, out TEnum value) where TEnum : struct, Enum
    {
        var cleaned = text.Replace("-", "").Replace("_", "");
        value = default;
        return !cleaned.All(char.IsDigit) && Enum.TryParse(cleaned, ignoreCase: true, out value) && Enum.IsDefined(value);
    }
}

internal static partial class ConfigPatterns
{
    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    public static partial Regex SecretName();
}
