using System.Net;
using static Offero.Api.IntegrationTests.TestCatalogue;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class CatalogueEndpointsTests(PostGisFixture database)
{
    private readonly HttpClient _client = database.Factory.CreateClient();

    [Fact]
    public async Task Sale_detail_has_source_last_checked_and_stores_nearest_first()
    {
        var sale = await _client.GetJsonAsync($"/api/v1/sales/{S1}?lat=52.4573&lng=13.3210");

        sale["sourceUrl"]!.GetValue<string>().ShouldBe($"https://example.com/test/{S1}");
        sale["lastCheckedAt"].ShouldNotBeNull();
        sale["discountMinPct"]!.GetValue<int>().ShouldBe(20);
        sale["discountMaxPct"]!.GetValue<int>().ShouldBe(50);
        var stores = sale["stores"]!.AsArray();
        stores.Count.ShouldBe(2);
        stores[0]!["id"]!.GetValue<string>().ShouldBe(StoreA2.ToString()); // Steglitz is nearest to the given point
    }

    [Fact]
    public async Task Online_sale_detail_has_no_stores()
    {
        var sale = await _client.GetJsonAsync($"/api/v1/sales/{S3}");

        sale["stores"]!.AsArray().ShouldBeEmpty();
        sale["endsAt"].ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(HiddenSales))]
    public async Task Hidden_sales_are_not_found(Guid id)
    {
        var response = await _client.GetAsync($"/api/v1/sales/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    public static TheoryData<Guid> HiddenSales() => new() { S5, S6, S7, Guid.NewGuid() };

    [Fact]
    public async Task Stores_near_a_point_nearest_first()
    {
        var result = await _client.GetJsonAsync("/api/v1/stores?lat=52.5219&lng=13.4132&radiusKm=6");

        result.Ids().ShouldBe(new[] { StoreA1, StoreB1 }, ignoreOrder: false);
    }

    [Fact]
    public async Task Store_detail_lists_sales_valid_in_that_store()
    {
        var store = await _client.GetJsonAsync($"/api/v1/stores/{StoreA2}");

        store["store"]!["name"]!.GetValue<string>().ShouldBe("Test Mode Steglitz");
        store["store"]!["lat"]!.GetValue<double>().ShouldBe(52.4573, 0.0001);
        store["sales"]!.AsArray().Select(s => Guid.Parse(s!["id"]!.GetValue<string>()))
            .ShouldBe(new[] { S4, S1 }, ignoreOrder: false); // ending soonest first
    }

    [Fact]
    public async Task Retailer_page_and_list()
    {
        var retailer = await _client.GetJsonAsync("/api/v1/retailers/test-mode");
        retailer["stores"]!.AsArray().Count.ShouldBe(2);
        retailer["activeSaleCount"]!.GetValue<int>().ShouldBe(2);
        retailer["brands"]![0]!["name"]!.GetValue<string>().ShouldBe("Brand X");

        var list = await _client.GetJsonAsync("/api/v1/retailers");
        list.AsArray().Select(r => r!["slug"]!.GetValue<string>()).ShouldContain("test-online");

        (await _client.GetAsync("/api/v1/retailers/does-not-exist")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reference_data()
    {
        var cities = await _client.GetJsonAsync("/api/v1/cities");
        cities.AsArray().Single()!["slug"]!.GetValue<string>().ShouldBe("berlin");

        var categories = await _client.GetJsonAsync("/api/v1/categories", "en");
        categories.AsArray().Select(c => c!["name"]!.GetValue<string>()).ShouldContain("Women");

        var brands = await _client.GetJsonAsync("/api/v1/brands");
        brands.AsArray().Count.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Postcode_lookup()
    {
        var postcode = await _client.GetJsonAsync("/api/v1/geo/postcodes/10178");
        postcode["lat"]!.GetValue<double>().ShouldBe(52.5219, 0.0001);

        (await _client.GetAsync("/api/v1/geo/postcodes/99999")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetAsync("/api/v1/geo/postcodes/abc")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
