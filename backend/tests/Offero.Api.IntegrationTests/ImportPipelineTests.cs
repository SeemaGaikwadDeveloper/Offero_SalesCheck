using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Offero.Infrastructure.Jobs;
using Offero.Infrastructure.Persistence;
using static Offero.Api.IntegrationTests.StaffClient;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class ImportPipelineTests(PostGisFixture database)
{
    private OfferoApiFactory Factory => database.ImportFactory;

    private const string Header =
        "aw_product_id,merchant_name,product_name,brand_name,category_name,search_price,product_price_old,currency,aw_deep_link,promotional_text,valid_from,valid_to,in_stock";

    /// <summary>Writes a feed with one row per (price, old price); returns the file name.</summary>
    private string WriteFeed(string name, string? promo, params (decimal Price, decimal Old)[] rows)
    {
        var csv = new StringBuilder(Header).Append('\n');
        var i = 0;
        foreach (var (price, old) in rows)
        {
            i++;
            csv.Append(CultureInfo.InvariantCulture,
                $"T-{name}-{i},Test,Damen Jacke {i},Testmarke,Damen > Jacken,{price},{old},EUR,https://example.com/p/{i},\"{promo}\",,,1\n");
        }
        File.WriteAllText(Path.Combine(database.FeedDirectory, name + ".csv"), csv.ToString());
        return name + ".csv";
    }

    private static async Task<Guid> CreateRetailerAsync(HttpClient admin, string slug)
    {
        var retailer = await (await admin.PostAsJsonAsync("/api/v1/admin/retailers", new
        {
            name = $"Import {slug}", slug, websiteUrl = "https://example.com/" + slug, logoUrl = (string?)null,
            description = (string?)null, shipsToDe = true, status = "active", brandIds = Array.Empty<Guid>(),
        })).ReadJsonAsync(HttpStatusCode.Created);
        return Guid.Parse(retailer["id"]!.GetValue<string>());
    }

    private static object SourceBody(Guid retailerId, string file, bool autoPublish = false, bool termsReviewed = true, string? cron = null,
        bool enabled = true) => new
    {
        name = "Feed " + file,
        connectorType = "affiliate-feed",
        retailerId,
        configuration = new { filePath = file, landingUrl = "https://example.com/sale/" + file, minDiscountPct = 10, minDiscountedProducts = 2 },
        scheduleCron = cron,
        isEnabled = enabled,
        autoPublish,
        expireWhenMissing = true,
        termsReviewed,
        termsNotes = termsReviewed ? "Test programme terms checked." : null,
    };

    private static async Task<Guid> CreateSourceAsync(HttpClient admin, object body) =>
        Guid.Parse((await (await admin.PostAsJsonAsync("/api/v1/admin/data-sources", body))
            .ReadJsonAsync(HttpStatusCode.Created))["id"]!.GetValue<string>());

    private static async Task<JsonNode> RunAsync(HttpClient admin, Guid sourceId)
    {
        var accepted = await (await admin.PostAsync($"/api/v1/admin/data-sources/{sourceId}/run", null)).ReadJsonAsync(HttpStatusCode.Accepted);
        var runId = accepted["runId"]!.GetValue<string>(); // jobs are off in tests: the run happened inline
        return await (await admin.GetAsync($"/api/v1/admin/import-runs/{runId}")).ReadJsonAsync(HttpStatusCode.OK);
    }

    private static Guid SaleIdOf(JsonNode runDetail) =>
        Guid.Parse(runDetail["items"]![0]!["saleId"]!.GetValue<string>());

    private static async Task<JsonNode> SaleAsync(HttpClient admin, Guid id) =>
        await (await admin.GetAsync($"/api/v1/admin/sales/{id}")).ReadJsonAsync(HttpStatusCode.OK);

    [Fact]
    public async Task Feed_with_discounted_products_creates_one_sale_waiting_for_review()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-create");
        var file = WriteFeed("create", null, (80m, 100m), (60m, 100m), (99m, 100m), (50m, 50m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file));

        var run = await RunAsync(admin, sourceId);

        run["run"]!["status"]!.GetValue<string>().ShouldBe("succeeded");
        run["run"]!["itemsCreated"]!.GetValue<int>().ShouldBe(1);
        run["items"]![0]!["outcome"]!.GetValue<string>().ShouldBe("created");
        run["items"]![0]!["payload"]!["discountedProducts"]!.GetValue<int>().ShouldBe(2);

        var sale = await SaleAsync(admin, SaleIdOf(run));
        sale["status"]!.GetValue<string>().ShouldBe("pendingReview");
        sale["discountMinPct"]!.GetValue<int>().ShouldBe(20);
        sale["discountMaxPct"]!.GetValue<int>().ShouldBe(40);
        sale["dataSourceId"]!.GetValue<string>().ShouldBe(sourceId.ToString());
        sale["sourceUrl"]!.GetValue<string>().ShouldBe("https://example.com/sale/" + file);
        sale["description"]!.GetValue<string>().ShouldContain("Produktfeed");
    }

    [Fact]
    public async Task Same_feed_again_is_unchanged_and_a_changed_feed_updates_the_sale()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-update");
        var file = WriteFeed("update", null, (80m, 100m), (70m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file));

        var first = await RunAsync(admin, sourceId);
        var saleId = SaleIdOf(first);

        var second = await RunAsync(admin, sourceId);
        second["run"]!["itemsUnchanged"]!.GetValue<int>().ShouldBe(1);
        SaleIdOf(second).ShouldBe(saleId);

        WriteFeed("update", null, (80m, 100m), (50m, 100m));
        var third = await RunAsync(admin, sourceId);
        third["run"]!["itemsUpdated"]!.GetValue<int>().ShouldBe(1);
        (await SaleAsync(admin, saleId))["discountMaxPct"]!.GetValue<int>().ShouldBe(50);
    }

    [Fact]
    public async Task Auto_published_sale_expires_when_the_feed_has_no_more_discounts()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var anonymous = Factory.CreateClient();
        var retailerId = await CreateRetailerAsync(admin, "imp-expire");
        var file = WriteFeed("expire", null, (80m, 100m), (70m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file, autoPublish: true));

        var saleId = SaleIdOf(await RunAsync(admin, sourceId));
        (await SaleAsync(admin, saleId))["status"]!.GetValue<string>().ShouldBe("published");
        (await anonymous.GetAsync($"/api/v1/sales/{saleId}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        WriteFeed("expire", null, (100m, 100m), (100m, 100m));
        var run = await RunAsync(admin, sourceId);

        run["run"]!["salesExpired"]!.GetValue<int>().ShouldBe(1);
        (await SaleAsync(admin, saleId))["status"]!.GetValue<string>().ShouldBe("expired");
        (await anonymous.GetAsync($"/api/v1/sales/{saleId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Source_without_terms_review_is_refused_by_the_compliance_gate()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-gate");
        var file = WriteFeed("gate", null, (80m, 100m), (70m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file, termsReviewed: false, enabled: false));

        (await (await admin.GetAsync($"/api/v1/admin/data-sources/{sourceId}")).ReadJsonAsync(HttpStatusCode.OK))
            ["complianceOk"]!.GetValue<bool>().ShouldBeFalse();

        var run = await RunAsync(admin, sourceId);

        run["run"]!["status"]!.GetValue<string>().ShouldBe("failed");
        run["run"]!["itemsSeen"]!.GetValue<int>().ShouldBe(0);
        run["errors"]![0]!["code"]!.GetValue<string>().ShouldBe("compliance");
    }

    [Fact]
    public async Task Missing_feed_file_fails_the_run_with_an_error()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-missing");
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, "does-not-exist.csv"));

        var run = await RunAsync(admin, sourceId);

        run["run"]!["status"]!.GetValue<string>().ShouldBe("failed");
        run["errors"]![0]!["code"]!.GetValue<string>().ShouldBe("fetch");
    }

    [Fact]
    public async Task Exact_duplicate_of_a_manual_sale_is_not_created()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-exact");
        await CreateManualSaleAsync(admin, retailerId, "Winterschlussverkauf Kranichhaus bis zu 40 %");
        var file = WriteFeed("exact", "Winterschlussverkauf Kranichhaus: bis zu 40 %", (80m, 100m), (60m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file));

        var run = await RunAsync(admin, sourceId);

        run["run"]!["itemsDuplicate"]!.GetValue<int>().ShouldBe(1);
        run["run"]!["itemsCreated"]!.GetValue<int>().ShouldBe(0);
    }

    [Fact]
    public async Task Similar_sale_is_flagged_for_review_and_can_be_merged()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-fuzzy");
        var manualId = await CreateManualSaleAsync(admin, retailerId, "Winterschlussverkauf Fuchshaus bis zu 40 % auf Mäntel");
        var file = WriteFeed("fuzzy", "Winterschlussverkauf Fuchshaus: bis zu 40 %", (80m, 100m), (60m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file, autoPublish: true));

        var run = await RunAsync(admin, sourceId);
        var importedId = SaleIdOf(run);
        (await SaleAsync(admin, importedId))["status"]!.GetValue<string>()
            .ShouldBe("pendingReview"); // auto-publish is held back while a possible duplicate is open

        var list = await (await admin.GetAsync("/api/v1/admin/duplicates")).ReadJsonAsync(HttpStatusCode.OK);
        var pair = list["items"]!.AsArray().Single(p => p!["sale"]!["id"]!.GetValue<string>() == importedId.ToString())!;
        pair["existing"]!["id"]!.GetValue<string>().ShouldBe(manualId.ToString());
        pair["score"]!.GetValue<double>().ShouldBeGreaterThanOrEqualTo(0.6);

        var merged = await (await admin.PostAsJsonAsync($"/api/v1/admin/duplicates/{pair["id"]!.GetValue<string>()}/merge", new { keepSaleId = manualId }))
            .ReadJsonAsync(HttpStatusCode.OK);
        merged["status"]!.GetValue<string>().ShouldBe("merged");
        (await SaleAsync(admin, importedId))["status"]!.GetValue<string>().ShouldBe("removed");

        // The feed still lists the campaign, but a sale staff removed is never revived.
        var again = await RunAsync(admin, sourceId);
        again["run"]!["itemsSkipped"]!.GetValue<int>().ShouldBe(1);
        again["run"]!["itemsCreated"]!.GetValue<int>().ShouldBe(0);
    }

    [Fact]
    public async Task Expiry_job_expires_published_sales_whose_end_has_passed()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-job");
        var file = WriteFeed("job", null, (80m, 100m), (70m, 100m));
        var sourceId = await CreateSourceAsync(admin, SourceBody(retailerId, file, autoPublish: true));
        var saleId = SaleIdOf(await RunAsync(admin, sourceId));

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OfferoDbContext>();
            var past = DateTimeOffset.UtcNow.AddHours(-1);
            await db.Sales.Where(s => s.Id == saleId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.StartsAt, past.AddDays(-1)).SetProperty(s => s.EndsAt, past));

            var expired = await scope.ServiceProvider.GetRequiredService<SaleExpiryJob>().RunAsync(CancellationToken.None);
            expired.ShouldBeGreaterThanOrEqualTo(1);
        }

        (await SaleAsync(admin, saleId))["status"]!.GetValue<string>().ShouldBe("expired");
    }

    [Theory]
    [InlineData("scheduleCron", "{\"cron\":\"* * * * *\"}")]
    [InlineData("configuration", "{\"filePath\":\"../outside.csv\"}")]
    [InlineData("configuration", "{\"filePath\":\"/etc/passwd.csv\"}")]
    [InlineData("connectorType", "{\"connector\":\"no-such-connector\"}")]
    [InlineData("termsReviewed", "{\"terms\":false}")]
    public async Task Invalid_data_sources_are_rejected(string field, string variant)
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "imp-invalid-" + Math.Abs(variant.GetHashCode()));
        var v = JsonNode.Parse(variant)!.AsObject();
        var body = new
        {
            name = "Invalid source",
            connectorType = v["connector"]?.GetValue<string>() ?? "affiliate-feed",
            retailerId,
            configuration = new
            {
                filePath = v["filePath"]?.GetValue<string>() ?? "ok.csv",
                landingUrl = "https://example.com/sale",
            },
            scheduleCron = v["cron"]?.GetValue<string>(),
            isEnabled = true,
            autoPublish = false,
            expireWhenMissing = true,
            termsReviewed = v["terms"]?.GetValue<bool>() ?? true,
            termsNotes = "checked",
        };

        var problem = await (await admin.PostAsJsonAsync("/api/v1/admin/data-sources", body)).ReadJsonAsync(HttpStatusCode.BadRequest);

        problem["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue(problem.ToJsonString());
    }

    [Fact]
    public async Task Editors_can_read_but_not_change_data_sources()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);

        (await editor.GetAsync("/api/v1/admin/data-sources")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await editor.GetAsync("/api/v1/admin/connectors")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await editor.PostAsJsonAsync("/api/v1/admin/data-sources", SourceBody(Guid.NewGuid(), "x.csv")))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> CreateManualSaleAsync(HttpClient admin, Guid retailerId, string title)
    {
        var sale = await (await admin.PostAsJsonAsync("/api/v1/admin/sales", new
        {
            retailerId, title, description = (string?)null, language = "de",
            translations = Array.Empty<object>(),
            saleType = "seasonal", channel = "online", discountMinPct = (int?)null, discountMaxPct = 40, discountText = (string?)null,
            startsAt = DateTimeOffset.UtcNow.AddSeconds(-5), endsAt = DateTimeOffset.UtcNow.AddDays(10),
            appliesToAllStores = true, storeIds = Array.Empty<Guid>(), brandIds = Array.Empty<Guid>(), categoryIds = Array.Empty<Guid>(),
            sourceUrl = "https://example.com/manual/" + Uri.EscapeDataString(title),
        })).ReadJsonAsync(HttpStatusCode.Created);
        return Guid.Parse(sale["id"]!.GetValue<string>());
    }
}
