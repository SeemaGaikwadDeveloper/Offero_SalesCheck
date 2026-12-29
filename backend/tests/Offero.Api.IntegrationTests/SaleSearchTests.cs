using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using static Offero.Api.IntegrationTests.TestCatalogue;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class SaleSearchTests(PostGisFixture database)
{
    private readonly HttpClient _client = database.Factory.CreateClient();

    private static string Near(double radiusKm) => string.Create(CultureInfo.InvariantCulture,
        $"lat={Alexanderplatz.Lat}&lng={Alexanderplatz.Lng}&radiusKm={radiusKm}");

    [Fact]
    public async Task City_wide_search_returns_all_visible_sales_only()
    {
        var result = await _client.GetJsonAsync("/api/v1/sales");

        result.Ids().ShouldBe(new[] { S1, S2, S3, S4 }, ignoreOrder: true);
        result["total"]!.GetValue<int>().ShouldBe(4);
        result["center"]!["source"]!.GetValue<string>().ShouldBe("city");
    }

    [Fact]
    public async Task Small_radius_finds_nearby_store_sales_plus_online_sales()
    {
        var result = await _client.GetJsonAsync($"/api/v1/sales?{Near(2)}");

        // S1 via store A1; S2 (both) and S3 (online) via their online channel.
        result.Ids().ShouldBe(new[] { S1, S2, S3 }, ignoreOrder: true);
    }

    [Fact]
    public async Task Excluding_online_keeps_only_sales_with_a_store_in_the_radius()
    {
        (await _client.GetJsonAsync($"/api/v1/sales?{Near(2)}&includeOnline=false")).Ids().ShouldBe(new[] { S1 }, ignoreOrder: false);
        (await _client.GetJsonAsync($"/api/v1/sales?{Near(6)}&channel=inStore")).Ids().ShouldBe(new[] { S1, S2 }, ignoreOrder: true);
    }

    [Fact]
    public async Task Sale_limited_to_specific_stores_is_found_only_near_those_stores()
    {
        (await _client.GetJsonAsync($"/api/v1/sales?{Near(6)}&includeOnline=false")).Ids().ShouldNotContain(S4);
        (await _client.GetJsonAsync("/api/v1/sales?lat=52.4573&lng=13.3210&radiusKm=1&includeOnline=false"))
            .Ids().ShouldBe(new[] { S1, S4 }, ignoreOrder: true);
    }

    [Fact]
    public async Task Distance_sort_orders_by_nearest_store_and_reports_metres()
    {
        var result = await _client.GetJsonAsync($"/api/v1/sales?{Near(6)}&sort=distance");

        result.Ids().ShouldBe(new[] { S1, S2, S3 }, ignoreOrder: false);
        var items = result["items"]!.AsArray();
        items[0]!["distanceMeters"]!.GetValue<double>().ShouldBeLessThan(50);
        items[1]!["distanceMeters"]!.GetValue<double>().ShouldBeInRange(4800, 5800);
        items[2]!["distanceMeters"].ShouldBeNull();
    }

    [Fact]
    public async Task Discount_and_ending_soon_sorts()
    {
        (await _client.GetJsonAsync("/api/v1/sales?sort=discount")).Ids().ShouldBe(new[] { S3, S1, S4, S2 }, ignoreOrder: false);
        (await _client.GetJsonAsync("/api/v1/sales?sort=endingSoon")).Ids().ShouldBe(new[] { S2, S4, S1, S3 }, ignoreOrder: false);
    }

    [Theory]
    [InlineData("saleTypes=flash", new[] { "S2" })]
    [InlineData("saleTypes=seasonal&saleTypes=clearance", new[] { "S1", "S3" })]
    [InlineData("channel=online", new[] { "S2", "S3" })]
    [InlineData("minDiscount=45", new[] { "S1", "S3" })]
    [InlineData("q=sport", new[] { "S2" })]
    [InlineData("q=winter", new[] { "S1" })]
    public async Task Attribute_filters(string filter, string[] expected)
    {
        var map = new Dictionary<string, Guid> { ["S1"] = S1, ["S2"] = S2, ["S3"] = S3, ["S4"] = S4 };

        var result = await _client.GetJsonAsync($"/api/v1/sales?{filter}");

        result.Ids().ShouldBe(expected.Select(k => map[k]), ignoreOrder: true);
    }

    [Fact]
    public async Task Id_filters_for_brands_retailers_and_categories()
    {
        (await _client.GetJsonAsync($"/api/v1/sales?brandIds={BrandX}")).Ids().ShouldBe(new[] { S1 }, ignoreOrder: false);
        (await _client.GetJsonAsync($"/api/v1/sales?retailerIds={RetailerA}")).Ids().ShouldBe(new[] { S1, S4 }, ignoreOrder: true);

        var categories = await _client.GetJsonAsync("/api/v1/categories");
        var shoes = categories.AsArray().Single(c => c!["slug"]!.GetValue<string>() == "shoes")!["id"]!.GetValue<string>();
        (await _client.GetJsonAsync($"/api/v1/sales?categoryIds={shoes}")).Ids().ShouldBe(new[] { S2 }, ignoreOrder: false);
    }

    [Fact]
    public async Task Ends_before_filter_excludes_open_ended_and_later_sales()
    {
        var cutoff = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(6).ToString("O", CultureInfo.InvariantCulture));

        (await _client.GetJsonAsync($"/api/v1/sales?endsBefore={cutoff}")).Ids().ShouldBe(new[] { S2, S4 }, ignoreOrder: true);
    }

    [Fact]
    public async Task Facets_count_the_filtered_results()
    {
        var facets = (await _client.GetJsonAsync("/api/v1/sales"))["facets"]!;

        Counts(facets["saleTypes"]!).ShouldBe(new Dictionary<string, int>
        {
            ["seasonal"] = 1, ["midSeason"] = 1, ["clearance"] = 1, ["flash"] = 1,
        });
        Counts(facets["retailers"]!)[RetailerA.ToString()].ShouldBe(2);
        Counts(facets["brands"]!)[BrandX.ToString()].ShouldBe(1);
    }

    [Fact]
    public async Task Paging_returns_requested_slice()
    {
        var page = await _client.GetJsonAsync("/api/v1/sales?sort=discount&page=2&pageSize=2");

        page.Ids().ShouldBe(new[] { S4, S2 }, ignoreOrder: false);
        page["total"]!.GetValue<int>().ShouldBe(4);
        page["page"]!.GetValue<int>().ShouldBe(2);
    }

    [Fact]
    public async Task Postcode_search_uses_the_postcode_centroid()
    {
        var result = await _client.GetJsonAsync("/api/v1/sales?postcode=10178&radiusKm=1&includeOnline=false");

        result.Ids().ShouldBe(new[] { S1 }, ignoreOrder: false);
        result["center"]!["label"]!.GetValue<string>().ShouldBe("10178");
    }

    [Fact]
    public async Task Titles_are_localised_from_accept_language()
    {
        var en = await _client.GetJsonAsync($"/api/v1/sales?brandIds={BrandX}", "en-GB,en;q=0.9");
        var de = await _client.GetJsonAsync($"/api/v1/sales?brandIds={BrandX}", "de-DE");

        en["items"]![0]!["title"]!.GetValue<string>().ShouldBe("Winter sale test");
        de["items"]![0]!["title"]!.GetValue<string>().ShouldBe("Winterschlussverkauf Test");
    }

    [Fact]
    public async Task Enums_are_serialised_as_camel_case_strings()
    {
        var item = (await _client.GetJsonAsync($"/api/v1/sales?retailerIds={RetailerA}&sort=endingSoon"))["items"]![0]!;

        item["saleType"]!.GetValue<string>().ShouldBe("midSeason");
        item["channel"]!.GetValue<string>().ShouldBe("inStore");
    }

    [Theory]
    [InlineData("lat=52.5")]
    [InlineData("pageSize=500")]
    [InlineData("saleTypes=blackFriday")]
    [InlineData("radiusKm=500&lat=52.5&lng=13.4")]
    [InlineData("postcode=abc")]
    public async Task Invalid_parameters_return_validation_problems(string query)
    {
        var response = await _client.GetAsync($"/api/v1/sales?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Unknown_postcode_is_a_field_error()
    {
        var response = await _client.GetAsync("/api/v1/sales?postcode=99999");
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem["errors"]!["postcode"].ShouldNotBeNull();
    }

    private static Dictionary<string, int> Counts(JsonNode facet) =>
        facet.AsArray().ToDictionary(f => f!["key"]!.GetValue<string>(), f => f!["count"]!.GetValue<int>());
}
