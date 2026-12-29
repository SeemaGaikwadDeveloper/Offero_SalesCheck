using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Offero.Api.IntegrationTests.StaffClient;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class AdminWorkflowTests(PostGisFixture database)
{
    private OfferoApiFactory Factory => database.AdminFactory;

    private static readonly (double Lat, double Lng) Hackescher = (52.5225, 13.4022);

    /// <summary>Creates a retailer with one store (coordinates given, no geocoding) and returns their ids.</summary>
    private static async Task<(Guid RetailerId, Guid StoreId)> CreateRetailerWithStoreAsync(HttpClient editor, string slug)
    {
        var retailer = await (await editor.PostAsJsonAsync("/api/v1/admin/retailers", new
        {
            name = $"Workflow {slug}", slug, websiteUrl = "https://example.com/" + slug, logoUrl = (string?)null,
            description = "Test retailer", shipsToDe = true, status = "active", brandIds = Array.Empty<Guid>(),
        })).ReadJsonAsync(HttpStatusCode.Created);
        var retailerId = Guid.Parse(retailer["id"]!.GetValue<string>());

        var store = await (await editor.PostAsJsonAsync("/api/v1/admin/stores", new
        {
            retailerId, name = $"Workflow {slug} Mitte", street = "Rosenthaler Straße", houseNumber = "40", postcode = "10178",
            citySlug = "berlin", lat = Hackescher.Lat, lng = Hackescher.Lng, phone = "+49 30 123456", status = "active",
        })).ReadJsonAsync(HttpStatusCode.Created);

        return (retailerId, Guid.Parse(store["id"]!.GetValue<string>()));
    }

    private static object SaleBody(Guid retailerId, string title, int? max = 40, DateTimeOffset? starts = null) => new
    {
        retailerId, title, description = "Test", language = "de",
        translations = new[] { new { locale = "en", title = title + " (EN)", description = (string?)null } },
        saleType = "midSeason", channel = "inStore", discountMinPct = (int?)null, discountMaxPct = max, discountText = (string?)null,
        startsAt = starts ?? DateTimeOffset.UtcNow.AddHours(-1), endsAt = DateTimeOffset.UtcNow.AddDays(10),
        appliesToAllStores = true, storeIds = Array.Empty<Guid>(), brandIds = Array.Empty<Guid>(), categoryIds = Array.Empty<Guid>(),
        sourceUrl = "https://example.com/source/" + Uri.EscapeDataString(title),
    };

    private static async Task<bool> IsPublicAsync(HttpClient client, Guid saleId) =>
        (await client.GetAsync($"/api/v1/sales/{saleId}")).StatusCode == HttpStatusCode.OK;

    [Fact]
    public async Task Sale_goes_from_draft_through_review_to_public()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var anonymous = Factory.CreateClient();
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-a");

        var draft = await (await editor.PostAsJsonAsync("/api/v1/admin/sales", SaleBody(retailerId, "Workflow A Mid-Season")))
            .ReadJsonAsync(HttpStatusCode.Created);
        var saleId = Guid.Parse(draft["id"]!.GetValue<string>());
        draft["status"]!.GetValue<string>().ShouldBe("draft");
        (await IsPublicAsync(anonymous, saleId)).ShouldBeFalse();

        var pending = await (await editor.PostAsync($"/api/v1/admin/sales/{saleId}/submit", null)).ReadJsonAsync(HttpStatusCode.OK);
        pending["status"]!.GetValue<string>().ShouldBe("pendingReview");
        (await IsPublicAsync(anonymous, saleId)).ShouldBeFalse();

        // Editors cannot approve.
        (await editor.PostAsync($"/api/v1/admin/sales/{saleId}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var published = await (await admin.PostAsync($"/api/v1/admin/sales/{saleId}/approve", null)).ReadJsonAsync(HttpStatusCode.OK);
        published["status"]!.GetValue<string>().ShouldBe("published");
        published["isVisibleNow"]!.GetValue<bool>().ShouldBeTrue();

        var search = await anonymous.GetJsonAsync($"/api/v1/sales?retailerIds={retailerId}");
        search.Ids().ShouldBe(new[] { saleId }, ignoreOrder: false);
        (await anonymous.GetJsonAsync($"/api/v1/sales/{saleId}", "en"))["title"]!.GetValue<string>().ShouldBe("Workflow A Mid-Season (EN)");
    }

    [Fact]
    public async Task Editor_changes_to_a_published_sale_send_it_back_to_review()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-b");
        var saleId = await CreatePublishedAsync(editor, admin, retailerId, "Workflow B Sale");

        var edited = await (await editor.PutAsJsonAsync($"/api/v1/admin/sales/{saleId}", SaleBody(retailerId, "Workflow B Sale", max: 60)))
            .ReadJsonAsync(HttpStatusCode.OK);

        edited["status"]!.GetValue<string>().ShouldBe("pendingReview");
        edited["discountMaxPct"]!.GetValue<int>().ShouldBe(60);
        (await IsPublicAsync(Factory.CreateClient(), saleId)).ShouldBeFalse();

        // An admin's edit keeps it published.
        await admin.PostAsync($"/api/v1/admin/sales/{saleId}/approve", null);
        var adminEdit = await (await admin.PutAsJsonAsync($"/api/v1/admin/sales/{saleId}", SaleBody(retailerId, "Workflow B Sale", max: 65)))
            .ReadJsonAsync(HttpStatusCode.OK);
        adminEdit["status"]!.GetValue<string>().ShouldBe("published");
    }

    [Fact]
    public async Task Rejected_sale_keeps_the_note_and_can_be_resubmitted()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-c");
        var saleId = await CreateAsync(editor, retailerId, "Workflow C Sale");
        await editor.PostAsync($"/api/v1/admin/sales/{saleId}/submit", null);

        (await admin.PostAsJsonAsync($"/api/v1/admin/sales/{saleId}/reject", new { note = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var rejected = await (await admin.PostAsJsonAsync($"/api/v1/admin/sales/{saleId}/reject", new { note = "Source page shows other dates." }))
            .ReadJsonAsync(HttpStatusCode.OK);
        rejected["status"]!.GetValue<string>().ShouldBe("rejected");
        rejected["reviewNote"]!.GetValue<string>().ShouldBe("Source page shows other dates.");

        var resubmitted = await (await editor.PostAsync($"/api/v1/admin/sales/{saleId}/submit", null)).ReadJsonAsync(HttpStatusCode.OK);
        resubmitted["status"]!.GetValue<string>().ShouldBe("pendingReview");
    }

    [Fact]
    public async Task Unpublish_and_remove_hide_the_sale_and_invalid_transitions_conflict()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-d");
        var saleId = await CreatePublishedAsync(editor, admin, retailerId, "Workflow D Sale");

        (await admin.PostAsync($"/api/v1/admin/sales/{saleId}/unpublish", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await IsPublicAsync(Factory.CreateClient(), saleId)).ShouldBeFalse();
        (await admin.PostAsync($"/api/v1/admin/sales/{saleId}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict); // draft

        (await editor.DeleteAsync($"/api/v1/admin/sales/{saleId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var removed = await (await admin.DeleteAsync($"/api/v1/admin/sales/{saleId}")).ReadJsonAsync(HttpStatusCode.OK);
        removed["status"]!.GetValue<string>().ShouldBe("removed");

        (await editor.PutAsJsonAsync($"/api/v1/admin/sales/{saleId}", SaleBody(retailerId, "Workflow D Sale")))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Sale_validation_and_reference_checks()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-e");
        var (_, foreignStoreId) = await CreateRetailerWithStoreAsync(editor, "flow-e-other");

        // Store of another retailer.
        var body = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(SaleBody(retailerId, "Workflow E Sale")))!;
        body["appliesToAllStores"] = false;
        body["storeIds"] = new JsonArray(foreignStoreId.ToString());
        var foreign = await (await editor.PostAsJsonAsync("/api/v1/admin/sales", body)).ReadJsonAsync(HttpStatusCode.BadRequest);
        foreign["errors"]!["storeIds"].ShouldNotBeNull();

        // Unknown enum value in the body.
        body["appliesToAllStores"] = true;
        body["saleType"] = "blackFriday";
        (await editor.PostAsJsonAsync("/api/v1/admin/sales", body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Exact duplicate (same retailer, title, type and start day).
        var starts = new DateTimeOffset(DateTime.UtcNow.Date.AddHours(1), TimeSpan.Zero); // same UTC day for both
        (await editor.PostAsJsonAsync("/api/v1/admin/sales", SaleBody(retailerId, "Workflow E Dup", starts: starts))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var duplicate = await (await editor.PostAsJsonAsync("/api/v1/admin/sales", SaleBody(retailerId, "Workflow E Dup", starts: starts.AddMinutes(30))))
            .ReadJsonAsync(HttpStatusCode.BadRequest);
        duplicate["errors"]!["title"].ShouldNotBeNull();
    }

    [Fact]
    public async Task Retailer_slug_is_unique_and_retailers_with_sales_cannot_be_deleted()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var (retailerId, storeId) = await CreateRetailerWithStoreAsync(editor, "flow-f");

        var clash = await (await editor.PostAsJsonAsync("/api/v1/admin/retailers", new
        {
            name = "Clash", slug = "flow-f", websiteUrl = (string?)null, logoUrl = (string?)null, description = (string?)null,
            shipsToDe = true, status = "active", brandIds = Array.Empty<Guid>(),
        })).ReadJsonAsync(HttpStatusCode.BadRequest);
        clash["errors"]!["slug"].ShouldNotBeNull();

        await CreateAsync(editor, retailerId, "Workflow F Sale");
        (await admin.DeleteAsync($"/api/v1/admin/retailers/{retailerId}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var store = await (await editor.GetAsync($"/api/v1/admin/stores/{storeId}")).ReadJsonAsync(HttpStatusCode.OK);
        store["lat"]!.GetValue<double>().ShouldBe(Hackescher.Lat, 0.00001);
        store["city"]!.GetValue<string>().ShouldBe("Berlin");
    }

    [Fact]
    public async Task Store_without_coordinates_needs_geocoding_which_is_off_in_tests()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-g");

        var response = await editor.PostAsJsonAsync("/api/v1/admin/stores", new
        {
            retailerId, name = "No coordinates", street = "Alexanderplatz", houseNumber = "1", postcode = "10178",
            citySlug = (string?)null, lat = (double?)null, lng = (double?)null, phone = (string?)null, status = "active",
        });

        (await response.ReadJsonAsync(HttpStatusCode.BadRequest))["errors"]!["lat"].ShouldNotBeNull();
    }

    [Fact]
    public async Task Changes_are_recorded_in_the_audit_log_with_the_actor()
    {
        var editor = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var (retailerId, _) = await CreateRetailerWithStoreAsync(editor, "flow-h");
        var saleId = await CreatePublishedAsync(editor, admin, retailerId, "Workflow H Sale");

        (await editor.GetAsync("/api/v1/admin/audit-log")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var log = await (await admin.GetAsync($"/api/v1/admin/audit-log?entityType=sales&entityId={saleId}"))
            .ReadJsonAsync(HttpStatusCode.OK);
        var entries = log["items"]!.AsArray();
        entries.Select(e => e!["action"]!.GetValue<string>()).ShouldContain("create");
        entries.ShouldContain(e => e!["actorEmail"]!.GetValue<string>() == EditorEmail && e["action"]!.GetValue<string>() == "create");
        entries.ShouldContain(e => e!["actorEmail"]!.GetValue<string>() == AdminEmail
                                   && e["changes"]!.GetValue<string>().Contains("Published"));
    }

    [Fact]
    public async Task Dashboard_counts_sales_by_status()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);

        var stats = await (await admin.GetAsync("/api/v1/admin/sales/stats")).ReadJsonAsync(HttpStatusCode.OK);

        stats.AsArray().Select(s => s!["status"]!.GetValue<string>())
            .ShouldBe(new[] { "draft", "pendingReview", "published", "rejected", "expired", "removed" }, ignoreOrder: true);
    }

    private static async Task<Guid> CreateAsync(HttpClient editor, Guid retailerId, string title)
    {
        var sale = await (await editor.PostAsJsonAsync("/api/v1/admin/sales", SaleBody(retailerId, title))).ReadJsonAsync(HttpStatusCode.Created);
        return Guid.Parse(sale["id"]!.GetValue<string>());
    }

    private static async Task<Guid> CreatePublishedAsync(HttpClient editor, HttpClient admin, Guid retailerId, string title)
    {
        var id = await CreateAsync(editor, retailerId, title);
        (await editor.PostAsync($"/api/v1/admin/sales/{id}/submit", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PostAsync($"/api/v1/admin/sales/{id}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return id;
    }
}
