using System.Text.Json;
using Offero.Connectors.AffiliateFeed;
using Offero.Domain.Sales;

namespace Offero.Connectors.Tests;

public class CampaignBuilderTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private static AffiliateFeedConfig Config(string extra = "")
    {
        var json = "{\"filePath\":\"f.csv\",\"landingUrl\":\"https://example.com/sale\",\"minDiscountedProducts\":2"
                   + (extra.Length > 0 ? "," + extra : "") + "}";
        return AffiliateFeedConfig.Parse(JsonDocument.Parse(json).RootElement, out var problems)
               ?? throw new InvalidOperationException(string.Join(" ", problems));
    }

    private static FeedProduct P(string id, decimal price, decimal? old, string? promo = null, bool inStock = true, string? brand = "Marke",
        DateTimeOffset? from = null, DateTimeOffset? to = null, string? currency = "EUR") =>
        new(id, "Damen Jacke " + id, brand, "Damen > Jacken", price, old, currency, null, promo, from, to, inStock, null);

    [Fact]
    public void Builds_one_campaign_with_the_real_discount_range()
    {
        var item = CampaignBuilder.Build([P("1", 80, 100), P("2", 50, 100), P("3", 100, 100)], Config(), "Nordlicht", Now, out var stats);

        item.ShouldNotBeNull();
        stats.DiscountedProducts.ShouldBe(2);
        item.ExternalRef.ShouldBe(CampaignBuilder.ExternalRef);
        var sale = item.Candidate!;
        sale.DiscountMinPct.ShouldBe(20);
        sale.DiscountMaxPct.ShouldBe(50);
        sale.Title.ShouldBe("Nordlicht: bis zu 50 % Rabatt");
        sale.Description!.ShouldContain("Produktfeed");
        sale.SaleType.ShouldBe(SaleType.Other);
        sale.Channel.ShouldBe(SaleChannel.Online);
        sale.SourceUrl.ShouldBe("https://example.com/sale");
        sale.CategorySlugs.ShouldBe(new[] { "women" });
        sale.Translations.Single().Locale.ShouldBe("en");
    }

    [Fact]
    public void Too_few_discounted_products_means_no_sale()
    {
        CampaignBuilder.Build([P("1", 80, 100), P("2", 80, 80)], Config(), "X", Now, out _).ShouldBeNull(); // 1 of 2 needed
    }

    [Fact]
    public void Ignores_out_of_stock_foreign_currency_ended_small_and_implausible_discounts()
    {
        var products = new[]
        {
            P("ok1", 70, 100), P("ok2", 75, 100),
            P("stock", 50, 100, inStock: false),
            P("usd", 50, 100, currency: "USD"),
            P("ended", 50, 100, to: Now.AddHours(-1)),
            P("small", 95, 100),
            P("crazy", 5, 100),
        };
        var item = CampaignBuilder.Build(products, Config(), "X", Now, out var stats)!;

        stats.DiscountedProducts.ShouldBe(2);
        stats.ImplausibleDiscounts.ShouldBe(1);
        item.Candidate!.DiscountMaxPct.ShouldBe(30);
    }

    [Fact]
    public void Uses_the_retailers_promotion_text_and_its_sale_type()
    {
        var item = CampaignBuilder.Build(
            [P("1", 70, 100, "Mid-Season Sale bis 30 %"), P("2", 75, 100, "Mid-Season Sale bis 30 %"), P("3", 75, 100)],
            Config(), "X", Now, out _)!;

        item.Candidate!.Title.ShouldBe("Mid-Season Sale bis 30 %");
        item.Candidate.SaleType.ShouldBe(SaleType.MidSeason);
    }

    [Fact]
    public void Configured_sale_type_wins_and_dates_come_from_the_feed()
    {
        var from = Now.AddDays(-2);
        var to = Now.AddDays(5);
        var item = CampaignBuilder.Build(
            [P("1", 70, 100, "Flash", from: from, to: to), P("2", 75, 100, from: from.AddDays(1), to: to.AddDays(-1))],
            Config("\"saleType\":\"clearance\""), "X", Now, out _)!;

        item.Candidate!.SaleType.ShouldBe(SaleType.Clearance);
        item.Candidate.StartsAt.ShouldBe(from);
        item.Candidate.EndsAt.ShouldBe(to);
    }

    [Fact]
    public void End_is_unknown_when_any_product_has_no_end()
    {
        var item = CampaignBuilder.Build([P("1", 70, 100, to: Now.AddDays(3)), P("2", 70, 100)], Config(), "X", Now, out _)!;
        item.Candidate!.EndsAt.ShouldBeNull();
    }

    [Fact]
    public void Same_input_gives_the_same_payload()
    {
        var products = new[] { P("2", 70, 100), P("1", 60, 100) };
        var a = CampaignBuilder.Build(products, Config(), "X", Now, out _)!;
        var b = CampaignBuilder.Build(products.AsEnumerable().Reverse(), Config(), "X", Now, out _)!;
        a.Payload.GetRawText().ShouldBe(b.Payload.GetRawText());
    }
}
