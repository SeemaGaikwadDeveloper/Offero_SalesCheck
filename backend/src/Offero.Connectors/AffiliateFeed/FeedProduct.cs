using System.Globalization;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>One product row of an affiliate feed, with the fields Offero uses.</summary>
public sealed record FeedProduct(
    string Id,
    string Name,
    string? Brand,
    string? Category,
    decimal? Price,
    decimal? OldPrice,
    string? Currency,
    string? Link,
    string? PromotionalText,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    bool InStock,
    string? Merchant)
{
    /// <summary>Whole-percent discount, or null when there is no valid old price.</summary>
    public int? DiscountPct =>
        Price is { } price && OldPrice is { } old && old > 0 && price > 0 && price < old
            ? (int)Math.Round((old - price) / old * 100m, MidpointRounding.AwayFromZero)
            : null;
}

/// <summary>
/// Maps feed columns to <see cref="FeedProduct"/>. Understands Awin-style columns
/// (aw_product_id, search_price, product_price_old, …) and Google-Shopping-style ones (id, price, sale_price, …).
/// </summary>
public static class FeedParser
{
    private static readonly string[] IdColumns = ["aw_product_id", "product_id", "merchant_product_id", "id", "sku"];
    private static readonly string[] NameColumns = ["product_name", "title", "name"];
    private static readonly string[] BrandColumns = ["brand_name", "brand"];
    private static readonly string[] CategoryColumns = ["category_name", "merchant_category", "product_type", "category"];
    private static readonly string[] OldPriceColumns = ["product_price_old", "rrp_price", "old_price", "original_price", "base_price"];
    private static readonly string[] LinkColumns = ["aw_deep_link", "merchant_deep_link", "deep_link", "link", "product_url", "url"];
    private static readonly string[] PromoColumns = ["promotional_text", "promotion", "promo_text"];
    private static readonly string[] FromColumns = ["valid_from", "promotion_start", "sale_price_effective_from"];
    private static readonly string[] ToColumns = ["valid_to", "promotion_end", "sale_price_effective_to"];
    private static readonly string[] StockColumns = ["in_stock", "availability", "stock_status"];
    private static readonly string[] OutOfStock = ["0", "false", "no", "nein", "out of stock", "out_of_stock", "outofstock", "sold out"];

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static IEnumerable<FeedProduct> Parse(TextReader text, List<string>? problems = null)
    {
        var csv = new CsvReader(text);
        var header = csv.ReadHeader() ?? throw new FormatException("The feed is empty.");
        var columns = header.Select((h, i) => (Name: h.Trim().ToLowerInvariant(), Index: i))
            .GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Index);

        int? Col(params string[] names) => names.Select(n => columns.TryGetValue(n, out var i) ? i : (int?)null).FirstOrDefault(i => i is not null);

        var id = Col(IdColumns) ?? throw new FormatException("The feed has no product id column (e.g. aw_product_id).");
        var name = Col(NameColumns) ?? throw new FormatException("The feed has no product name column (e.g. product_name).");

        // Awin: search_price = current price. Google: sale_price = current price and price = regular price.
        int? price;
        int? oldPrice;
        if (Col("search_price") is { } search)
        {
            price = search;
            oldPrice = Col(OldPriceColumns);
        }
        else if (Col("sale_price") is { } sale)
        {
            price = sale;
            oldPrice = Col(OldPriceColumns) ?? Col("price");
        }
        else
        {
            price = Col("price", "store_price");
            oldPrice = Col(OldPriceColumns);
        }
        if (price is null || oldPrice is null)
        {
            throw new FormatException("The feed needs a current price and an old/regular price column to detect discounts.");
        }

        var brand = Col(BrandColumns);
        var category = Col(CategoryColumns);
        var currency = Col("currency");
        var link = Col(LinkColumns);
        var promo = Col(PromoColumns);
        var from = Col(FromColumns);
        var to = Col(ToColumns);
        var stock = Col(StockColumns);
        var merchant = Col("merchant_name", "merchant");

        var line = 1;
        while (csv.ReadRecord() is { } row)
        {
            line++;
            string? Get(int? index) => index is { } i && i < row.Count && !string.IsNullOrWhiteSpace(row[i]) ? row[i].Trim() : null;

            var productId = Get(id);
            var productName = Get(name);
            if (productId is null || productName is null)
            {
                problems?.Add($"Line {line}: missing product id or name; skipped.");
                continue;
            }

            var (current, currentCurrency) = ParsePrice(Get(price));
            var (old, oldCurrency) = ParsePrice(Get(oldPrice));
            var stockValue = Get(stock)?.ToLowerInvariant();

            yield return new FeedProduct(
                productId,
                productName,
                Get(brand),
                Get(category),
                current,
                old,
                (Get(currency) ?? currentCurrency ?? oldCurrency)?.ToUpperInvariant(),
                Get(link),
                Get(promo),
                ParseDate(Get(from), endOfDay: false),
                ParseDate(Get(to), endOfDay: true),
                stockValue is null || !OutOfStock.Contains(stockValue),
                Get(merchant));
        }
    }

    /// <summary>"29,99", "1.299,00 €", "1,299.00", "29.99 EUR" → amount (+ currency when given as text).</summary>
    public static (decimal? Amount, string? Currency) ParsePrice(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, null);
        }

        string? currency = null;
        var letters = new string(value.Where(char.IsLetter).ToArray());
        if (letters.Length == 3)
        {
            currency = letters.ToUpperInvariant();
        }
        else if (value.Contains('€'))
        {
            currency = "EUR";
        }

        var number = new string(value.Where(c => char.IsDigit(c) || c is ',' or '.' or '-').ToArray());
        var lastComma = number.LastIndexOf(',');
        var lastDot = number.LastIndexOf('.');
        if (lastComma >= 0 && lastDot >= 0)
        {
            number = lastComma > lastDot
                ? number.Replace(".", "").Replace(',', '.')   // 1.299,00
                : number.Replace(",", "");                    // 1,299.00
        }
        else if (lastComma >= 0)
        {
            number = number.Replace(',', '.');                // 29,99
        }

        return decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
            ? (amount, currency)
            : (null, currency);
    }

    /// <summary>ISO dates or date-times. A date without time means the start (or, for ends, the end) of that day in Berlin.</summary>
    public static DateTimeOffset? ParseDate(string? value, bool endOfDay)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        // Google uses "start/end" ranges in one column; take the matching half.
        if (value.Contains('/') && value.Contains('T'))
        {
            var parts = value.Split('/', 2);
            value = endOfDay ? parts[1] : parts[0];
        }

        if (DateOnly.TryParseExact(value, ["yyyy-MM-dd", "dd.MM.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            var local = date.ToDateTime(TimeOnly.MinValue);
            if (endOfDay)
            {
                local = local.AddDays(1);
            }
            return new DateTimeOffset(local, Berlin.GetUtcOffset(local)).ToUniversalTime();
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : null;
    }
}
