using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Offero.Connectors.Abstractions;
using Offero.Connectors.AffiliateFeed;
using Offero.Domain.Sales;

namespace Offero.Connectors.Tests;

/// <summary>The bundled SAMPLE feed (published to sample-feeds/) read end to end by the connector.</summary>
public class SampleFeedTests
{
    private static AffiliateFeedConnector Connector(ImportsOptions? options = null) => new(
        Substitute.For<IHttpClientFactory>(), Options.Create(options ?? new ImportsOptions()), TimeProvider.System,
        NullLogger<AffiliateFeedConnector>.Instance);

    private static ConnectorContext Context(string json) =>
        new(Guid.NewGuid(), Guid.NewGuid(), JsonDocument.Parse(json).RootElement, null, "Nordlicht Mode");

    [Fact]
    public async Task Sample_feed_gives_one_seasonal_campaign()
    {
        var connector = Connector();
        var items = await connector.FetchAsync(Context(connector.ExampleConfigurationJson), CancellationToken.None).ToListAsync();

        var sale = items.ShouldHaveSingleItem().Candidate!;
        sale.SaleType.ShouldBe(SaleType.Seasonal);
        sale.DiscountMinPct.ShouldBe(29);
        sale.DiscountMaxPct.ShouldBe(50);
        sale.Title.ShouldStartWith("Winterschlussverkauf online");
        sale.BrandNames.ShouldContain("Kranich Denim");
        sale.CategorySlugs.ShouldBe(new[] { "accessories", "men", "shoes", "women" }, ignoreOrder: true);
        items[0].Payload.GetProperty("discountedProducts").GetInt32().ShouldBe(8);
        items[0].Payload.GetProperty("ignoredImplausibleDiscounts").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Missing_file_is_reported()
    {
        var connector = Connector();
        await Should.ThrowAsync<FileNotFoundException>(async () =>
            await connector.FetchAsync(Context("""{"filePath":"nope.csv","landingUrl":"https://example.com"}"""), CancellationToken.None).ToListAsync());
    }

    [Fact]
    public void Unknown_secret_is_a_configuration_problem() =>
        Connector().ValidateConfiguration(JsonDocument.Parse("""{"urlSecret":"MISSING","landingUrl":"https://example.com"}""").RootElement)
            .ShouldHaveSingleItem().ShouldContain("MISSING");

    [Fact]
    public async Task Feed_larger_than_the_limit_is_refused()
    {
        var connector = Connector(new ImportsOptions { MaxFeedBytes = 100 });
        await Should.ThrowAsync<InvalidDataException>(async () =>
            await connector.FetchAsync(Context(connector.ExampleConfigurationJson), CancellationToken.None).ToListAsync());
    }
}
