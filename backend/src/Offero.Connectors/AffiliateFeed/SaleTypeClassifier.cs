using Offero.Domain.Sales;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>Guesses the sale type from a retailer's own promotion text (German and English keywords).</summary>
public static class SaleTypeClassifier
{
    // Checked in order: "mid season" must win over "season", "flash" over everything.
    private static readonly (SaleType Type, string[] Keywords)[] Rules =
    [
        (SaleType.Flash, ["flash", "blitz", "nur heute", "only today", "24h", "24 h", "48h", "48 h", "24 stunden"]),
        (SaleType.MidSeason, ["mid-season", "mid season", "midseason", "zwischensaison"]),
        (SaleType.Clearance, ["clearance", "ausverkauf", "räumung", "raeumung", "final sale", "last chance", "restposten", "lagerverkauf", "outlet"]),
        (SaleType.Seasonal, ["schlussverkauf", "summer sale", "sommer sale", "sommersale", "winter sale", "wintersale", "ssv", "wsv", "black friday", "cyber monday", "season sale", "saisonsale", "saison-sale"]),
    ];

    public static SaleType? Classify(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var lower = text.ToLowerInvariant();
        foreach (var (type, keywords) in Rules)
        {
            if (keywords.Any(lower.Contains))
            {
                return type;
            }
        }
        return null;
    }
}
