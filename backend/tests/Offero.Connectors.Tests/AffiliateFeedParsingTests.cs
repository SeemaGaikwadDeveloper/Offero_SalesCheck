using Offero.Connectors.AffiliateFeed;

namespace Offero.Connectors.Tests;

public class AffiliateFeedParsingTests
{
    [Fact]
    public void Csv_reader_handles_quotes_embedded_delimiters_and_line_breaks()
    {
        var reader = new CsvReader(new StringReader("a;b;c\n\"x;1\";\"say \"\"hi\"\"\";\"two\nlines\"\n"));

        reader.ReadHeader()!.ShouldBe(new[] { "a", "b", "c" });
        reader.Delimiter.ShouldBe(';');
        reader.ReadRecord()!.ShouldBe(new[] { "x;1", "say \"hi\"", "two\nlines" });
        reader.ReadRecord().ShouldBeNull();
    }

    [Theory]
    [InlineData("a,b,c", ',')]
    [InlineData("a;b;c", ';')]
    [InlineData("a\tb\tc", '\t')]
    [InlineData("a|b|c", '|')]
    [InlineData("\"x,y\";b;c", ';')]
    public void Delimiter_is_detected_from_the_header(string header, char expected) =>
        CsvReader.DetectDelimiter(header).ShouldBe(expected);

    [Theory]
    [InlineData("29,99", "29.99")]
    [InlineData("29.99 EUR", "29.99")]
    [InlineData("1.299,00 €", "1299.00")]
    [InlineData("1,299.00", "1299.00")]
    [InlineData("100", "100")]
    public void Prices_in_common_formats_are_parsed(string text, string expected) =>
        FeedParser.ParsePrice(text).Amount.ShouldBe(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Price_text_can_carry_the_currency() =>
        FeedParser.ParsePrice("29.99 USD").Currency.ShouldBe("USD");

    [Fact]
    public void Date_only_end_means_end_of_that_day_in_Berlin()
    {
        var end = FeedParser.ParseDate("2027-01-15", endOfDay: true);
        end.ShouldBe(new DateTimeOffset(2027, 1, 15, 23, 0, 0, TimeSpan.Zero)); // midnight CET = 23:00 UTC
    }

    [Fact]
    public void Awin_columns_are_mapped()
    {
        const string feed = """
            aw_product_id,product_name,brand_name,category_name,search_price,product_price_old,currency,promotional_text,in_stock
            1,Damen Mantel,Marke A,Damen > Mäntel,60,100,EUR,Mid-Season Sale,1
            2,Herren Hemd,Marke B,Herren,30,30,EUR,,0
            """;
        var products = FeedParser.Parse(new StringReader(feed)).ToList();

        products.Count.ShouldBe(2);
        products[0].DiscountPct.ShouldBe(40);
        products[0].PromotionalText.ShouldBe("Mid-Season Sale");
        products[1].DiscountPct.ShouldBeNull();
        products[1].InStock.ShouldBeFalse();
    }

    [Fact]
    public void Google_style_price_and_sale_price_are_mapped()
    {
        const string feed = """
            id,title,brand,product_type,price,sale_price,link
            g1,Sneaker Weiß,Marke C,Schuhe,99.00 EUR,69.30 EUR,https://example.com/g1
            """;
        var product = FeedParser.Parse(new StringReader(feed)).Single();

        product.OldPrice.ShouldBe(99.00m);
        product.Price.ShouldBe(69.30m);
        product.Currency.ShouldBe("EUR");
        product.DiscountPct.ShouldBe(30);
    }

    [Fact]
    public void Feed_without_price_columns_is_rejected() =>
        Should.Throw<FormatException>(() => FeedParser.Parse(new StringReader("id,title\n1,x\n")).ToList());

    [Theory]
    [InlineData("Flash Sale – nur heute!", "Flash")]
    [InlineData("Mid-Season-Sale: bis zu 40 %", "MidSeason")]
    [InlineData("Großer Räumungsverkauf", "Clearance")]
    [InlineData("Winterschlussverkauf online", "Seasonal")]
    [InlineData("Neue Kollektion", null)]
    public void Sale_type_is_classified_from_the_promotion_text(string text, string? expected) =>
        (SaleTypeClassifier.Classify(text)?.ToString()).ShouldBe(expected);

    [Fact]
    public void Categories_are_mapped_by_keyword_without_women_counting_as_men()
    {
        CategoryMapper.Map("Damen > Schuhe > Stiefel", "Chelsea Boots").ShouldBe(new[] { "women", "shoes" }, ignoreOrder: true);
        CategoryMapper.Map("Women > Dresses", null).ShouldBe(new[] { "women" });
        CategoryMapper.Map("Herren > Accessoires", "Schal").ShouldBe(new[] { "men", "accessories" }, ignoreOrder: true);
    }
}
