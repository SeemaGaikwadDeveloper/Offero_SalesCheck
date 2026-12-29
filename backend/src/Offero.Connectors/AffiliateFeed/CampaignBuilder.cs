using System.Globalization;
using System.Text.Json;
using Offero.Connectors.Abstractions;
using Offero.Domain.Sales;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>
/// Turns the discounted products of a retailer's feed into one sale campaign.
/// Everything comes from the feed: the discount range is the real range of the reduced products,
/// dates come from the feed's validity columns, the title from the retailer's promotion text when
/// it has one. The description says plainly that the sale was derived from the product feed.
/// </summary>
public static class CampaignBuilder
{
    public const string ExternalRef = "campaign";

    /// <summary>Discounts above this are treated as feed errors and ignored.</summary>
    public const int MaxPlausibleDiscountPct = 90;

    public static RawSaleItem? Build(
        IEnumerable<FeedProduct> products, AffiliateFeedConfig config, string retailerName, DateTimeOffset now, out CampaignStats stats)
    {
        var total = 0;
        var implausible = 0;
        var discounted = new List<(FeedProduct Product, int Pct)>();
        foreach (var p in products)
        {
            total++;
            if (config.MerchantName is { } merchant && !string.Equals(p.Merchant, merchant, StringComparison.OrdinalIgnoreCase)) continue;
            if (!p.InStock) continue;
            if (p.Currency is { } currency && currency != "EUR") continue;
            if (p.ValidTo is { } to && to <= now) continue;
            if (p.DiscountPct is not { } pct || pct < config.MinDiscountPct) continue;
            if (pct > MaxPlausibleDiscountPct)
            {
                implausible++;
                continue;
            }
            discounted.Add((p, pct));
        }

        stats = new CampaignStats(total, discounted.Count, implausible);
        if (discounted.Count < config.MinDiscountedProducts)
        {
            return null; // not (or no longer) a sale
        }

        var minPct = discounted.Min(d => d.Pct);
        var maxPct = discounted.Max(d => d.Pct);
        var promo = discounted
            .Select(d => d.Product.PromotionalText)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .GroupBy(t => t!.Trim())
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key)
            .FirstOrDefault();

        var saleType = config.SaleType ?? SaleTypeClassifier.Classify(promo) ?? SaleType.Other;
        var starts = discounted.Select(d => d.Product.ValidFrom).Where(d => d is not null).Min();
        var ends = discounted.All(d => d.Product.ValidTo is not null) ? discounted.Max(d => d.Product.ValidTo) : null;
        if (starts is not null && ends is not null && ends <= starts)
        {
            ends = null;
        }

        var range = minPct == maxPct
            ? $"{maxPct} %"
            : string.Create(CultureInfo.InvariantCulture, $"{minPct}–{maxPct} %");
        var count = discounted.Count;
        var titleDe = promo is not null ? Shorten(promo) : $"{retailerName}: bis zu {maxPct} % Rabatt";
        var descriptionDe = $"Aus dem Produktfeed des Händlers abgeleitet: {count} reduzierte Artikel, {range} Rabatt.";
        var descriptionEn = $"Derived from the retailer's product feed: {count} reduced items, {range.Replace(" %", "%")} off.";

        List<CandidateTranslation> translations = [];
        string title;
        string description;
        if (config.Language == "en")
        {
            title = promo is not null ? Shorten(promo) : $"{retailerName}: up to {maxPct}% off";
            description = descriptionEn;
            if (promo is null) translations.Add(new CandidateTranslation("de", titleDe, descriptionDe));
        }
        else
        {
            title = titleDe;
            description = descriptionDe;
            // Our own template text can be translated; the retailer's promotion text is kept as written.
            translations.Add(new CandidateTranslation("en", promo is null ? $"{retailerName}: up to {maxPct}% off" : Shorten(promo), descriptionEn));
        }

        var brands = discounted
            .Where(d => !string.IsNullOrWhiteSpace(d.Product.Brand))
            .GroupBy(d => d.Product.Brand!.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Take(30)
            .Select(g => g.Key)
            .ToList();
        var categories = discounted
            .SelectMany(d => CategoryMapper.Map(d.Product.Category, d.Product.Name))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        var candidate = new SaleCandidate(
            title, description, config.Language, saleType, config.Channel,
            minPct, maxPct, null, starts, ends, config.LandingUrl, brands, categories, translations);

        var payload = JsonSerializer.SerializeToElement(new
        {
            retailer = retailerName,
            merchant = config.MerchantName,
            productsInFeed = total,
            discountedProducts = count,
            ignoredImplausibleDiscounts = implausible,
            minDiscountPct = minPct,
            maxDiscountPct = maxPct,
            promotionalText = promo,
            validFrom = starts,
            validTo = ends,
            products = discounted
                .OrderByDescending(d => d.Pct).ThenBy(d => d.Product.Id, StringComparer.Ordinal)
                .Take(25)
                .Select(d => new
                {
                    id = d.Product.Id,
                    name = d.Product.Name,
                    brand = d.Product.Brand,
                    price = d.Product.Price,
                    oldPrice = d.Product.OldPrice,
                    discountPct = d.Pct,
                    link = d.Product.Link,
                }),
        }, JsonOptions);

        return new RawSaleItem(ExternalRef, config.LandingUrl, payload, now, candidate);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string Shorten(string text) => text.Length <= 200 ? text : text[..197].TrimEnd() + "…";
}

public sealed record CampaignStats(int ProductsInFeed, int DiscountedProducts, int ImplausibleDiscounts);
