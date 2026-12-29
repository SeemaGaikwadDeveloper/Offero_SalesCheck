using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Offero.Domain.Accounts;
using Offero.Infrastructure.Jobs;
using Offero.Infrastructure.Persistence;
using static Offero.Api.IntegrationTests.StaffClient;

namespace Offero.Api.IntegrationTests;

/// <summary>Phase 4 end to end: register → confirm → follow → opt in → approved sale → e-mail → one-click unsubscribe.</summary>
[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class AccountAlertTests(PostGisFixture database)
{
    private OfferoApiFactory Factory => database.AccountFactory;
    private const string Password = "Sehr-Sicher-2026";

    // ------------------------------------------------------------------ helpers

    private async Task RunJobsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AlertMatchingJob>().RunAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<OutboxDispatchJob>().RunAsync(CancellationToken.None);
    }

    private async Task<OfferoDbContext> DbAsync(AsyncServiceScope scope) =>
        await Task.FromResult(scope.ServiceProvider.GetRequiredService<OfferoDbContext>());

    /// <summary>Registers, confirms via the e-mailed link and returns a signed-in client.</summary>
    private async Task<(HttpClient Client, Guid UserId)> RegisterConfirmedAsync(string email, string locale = "de")
    {
        var client = Factory.CreateClient();
        await client.RefreshAntiforgeryAsync();
        (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password, displayName = "Kim", preferredLocale = locale }))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await RunJobsAsync();
        var mail = Factory.Emails.To(email).Last();
        var link = new Uri(FakeEmailSender.Link(mail, "/account/confirm"));
        var query = HttpUtility.ParseQueryString(link.Query);

        var me = await (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { userId = query["userId"], token = query["token"] }))
            .ReadJsonAsync(HttpStatusCode.OK);
        me["emailConfirmed"]!.GetValue<bool>().ShouldBeTrue();
        await client.RefreshAntiforgeryAsync(); // tokens are bound to the signed-in user
        return (client, Guid.Parse(query["userId"]!));
    }

    private async Task OptInAsync(HttpClient client, string email)
    {
        (await (await client.PostAsJsonAsync("/api/v1/me/consents/email-alerts", new { granted = true })).ReadJsonAsync(HttpStatusCode.OK))
            ["consent"]!.GetValue<string>().ShouldBe("pending");
        await RunJobsAsync();
        var link = new Uri(FakeEmailSender.Link(Factory.Emails.To(email).Last(), "/alerts/confirm"));
        var token = HttpUtility.ParseQueryString(link.Query)["token"];
        (await Factory.CreateClient().PostAsJsonAsync("/api/v1/notifications/optin/confirm", new { token }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<Guid> CreateRetailerAsync(HttpClient admin, string slug)
    {
        var retailer = await (await admin.PostAsJsonAsync("/api/v1/admin/retailers", new
        {
            name = $"Alert {slug}", slug, websiteUrl = "https://example.com/" + slug, logoUrl = (string?)null,
            description = (string?)null, shipsToDe = true, status = "active", brandIds = Array.Empty<Guid>(),
        })).ReadJsonAsync(HttpStatusCode.Created);
        return Guid.Parse(retailer["id"]!.GetValue<string>());
    }

    private static async Task<Guid> PublishOnlineSaleAsync(HttpClient admin, Guid retailerId, string title)
    {
        var sale = await (await admin.PostAsJsonAsync("/api/v1/admin/sales", new
        {
            retailerId, title, description = (string?)null, language = "de", translations = Array.Empty<object>(),
            saleType = "midSeason", channel = "online", discountMinPct = (int?)null, discountMaxPct = 40, discountText = (string?)null,
            startsAt = DateTimeOffset.UtcNow.AddHours(-1), endsAt = DateTimeOffset.UtcNow.AddDays(10),
            appliesToAllStores = true, storeIds = Array.Empty<Guid>(), brandIds = Array.Empty<Guid>(), categoryIds = Array.Empty<Guid>(),
            sourceUrl = "https://example.com/alert/" + Uri.EscapeDataString(title),
        })).ReadJsonAsync(HttpStatusCode.Created);
        var id = Guid.Parse(sale["id"]!.GetValue<string>());
        (await admin.PostAsync($"/api/v1/admin/sales/{id}/submit", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PostAsync($"/api/v1/admin/sales/{id}/approve", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return id;
    }

    // ------------------------------------------------------------------ tests

    [Fact]
    public async Task Sign_in_is_refused_until_the_email_is_confirmed()
    {
        var client = Factory.CreateClient();
        await client.RefreshAntiforgeryAsync();
        (await client.PostAsJsonAsync("/api/v1/auth/register", new { email = "unconfirmed@example.com", password = Password, displayName = (string?)null, preferredLocale = "en" }))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "unconfirmed@example.com", password = Password });
        (await login.ReadJsonAsync(HttpStatusCode.Forbidden))["code"]!.GetValue<string>().ShouldBe("emailNotConfirmed");

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "unconfirmed@example.com", password = "Wrong-Password-1" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // no hint without the right password

        await RunJobsAsync();
        var mail = Factory.Emails.To("unconfirmed@example.com").ShouldHaveSingleItem();
        mail.Subject.ShouldContain("confirm");
    }

    [Fact]
    public async Task Registration_does_not_reveal_known_addresses_but_checks_the_password()
    {
        var (_, _) = await RegisterConfirmedAsync("known@example.com");
        var client = Factory.CreateClient();
        await client.RefreshAntiforgeryAsync();

        (await client.PostAsJsonAsync("/api/v1/auth/register", new { email = "known@example.com", password = Password, displayName = (string?)null, preferredLocale = "de" }))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var weak = await client.PostAsJsonAsync("/api/v1/auth/register", new { email = "new-weak@example.com", password = "short", displayName = (string?)null, preferredLocale = "de" });
        (await weak.ReadJsonAsync(HttpStatusCode.BadRequest))["errors"]!["password"].ShouldNotBeNull();
    }

    [Fact]
    public async Task Password_reset_link_sets_a_new_password()
    {
        await RegisterConfirmedAsync("reset@example.com");
        var anonymous = Factory.CreateClient();
        await anonymous.RefreshAntiforgeryAsync();
        (await anonymous.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "reset@example.com" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await RunJobsAsync();

        var link = new Uri(FakeEmailSender.Link(Factory.Emails.To("reset@example.com").Last(), "/reset-password"));
        var query = HttpUtility.ParseQueryString(link.Query);
        (await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password", new { userId = query["userId"], token = query["token"], newPassword = "Ganz-Neu-2027x" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await anonymous.PostAsJsonAsync("/api/v1/auth/reset-password", new { userId = query["userId"], token = "bm9wZQ", newPassword = "Ganz-Neu-2027x" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await anonymous.LoginAsync("reset@example.com", "Ganz-Neu-2027x")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Followed_retailer_with_confirmed_alerts_gets_an_email_with_one_click_unsubscribe()
    {
        const string email = "follower@example.com";
        var (consumer, _) = await RegisterConfirmedAsync(email);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "alert-flow");

        (await consumer.PutAsync($"/api/v1/me/favourites/retailers/{retailerId}", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await consumer.GetFromJsonAsync<JsonNode>("/api/v1/me/favourites"))!["retailers"]![0]!["id"]!.GetValue<string>()
            .ShouldBe(retailerId.ToString());

        await OptInAsync(consumer, email);
        var alerts = await (await consumer.GetAsync("/api/v1/me/alerts")).ReadJsonAsync(HttpStatusCode.OK);
        alerts["consent"]!.GetValue<string>().ShouldBe("active");
        alerts["canReceive"]!.GetValue<bool>().ShouldBeTrue();

        var before = Factory.Emails.To(email).Count;
        await PublishOnlineSaleAsync(admin, retailerId, "Alert Flow Mid-Season");
        await RunJobsAsync();
        await RunJobsAsync(); // idempotent: no second e-mail

        var received = Factory.Emails.To(email).Skip(before).ShouldHaveSingleItem();
        received.Subject.ShouldContain("Alert Flow Mid-Season");
        received.HtmlBody.ShouldContain("/sales/");
        received.Headers["List-Unsubscribe-Post"].ShouldBe("List-Unsubscribe=One-Click");
        var oneClick = new Uri(received.Headers["List-Unsubscribe"].Trim('<', '>'));

        // What a mail client does for the "Unsubscribe" button: an anonymous POST, no cookies, no CSRF token.
        var unsubscribe = await Factory.CreateClient().PostAsync(oneClick.PathAndQuery,
            new FormUrlEncodedContent(new Dictionary<string, string> { ["List-Unsubscribe"] = "One-Click" }));
        unsubscribe.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await consumer.GetAsync("/api/v1/me/alerts")).ReadJsonAsync(HttpStatusCode.OK))["consent"]!.GetValue<string>().ShouldBe("none");

        await PublishOnlineSaleAsync(admin, retailerId, "Alert Flow Second Sale");
        await RunJobsAsync();
        Factory.Emails.To(email).Skip(before).Count().ShouldBe(1); // nothing after unsubscribing
    }

    [Fact]
    public async Task Sales_of_retailers_nobody_follows_send_nothing_and_digests_wait_for_their_hour()
    {
        const string email = "digest@example.com";
        var (consumer, userId) = await RegisterConfirmedAsync(email);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var followed = await CreateRetailerAsync(admin, "alert-digest");
        var other = await CreateRetailerAsync(admin, "alert-other");
        (await consumer.PutAsync($"/api/v1/me/favourites/retailers/{followed}", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await OptInAsync(consumer, email);

        var settings = (await consumer.GetFromJsonAsync<JsonNode>("/api/v1/me/alerts"))!["preferences"]!.AsObject();
        settings["frequency"] = "dailyDigest";
        settings["digestHour"] = 3;
        (await consumer.PutAsJsonAsync("/api/v1/me/alerts", settings)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var before = Factory.Emails.To(email).Count;
        await PublishOnlineSaleAsync(admin, other, "Alert Other Retailer Sale");
        var digestSale = await PublishOnlineSaleAsync(admin, followed, "Alert Digest Sale");
        await RunJobsAsync();

        Factory.Emails.To(email).Count.ShouldBe(before); // digest is not due yet
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = await DbAsync(scope);
        var items = await db.Outbox.Where(o => o.UserId == userId && o.SaleId != null).ToListAsync();
        var item = items.ShouldHaveSingleItem();
        item.SaleId.ShouldBe(digestSale);
        item.Status.ShouldBe(OutboxStatus.Pending);
        item.ScheduledFor.ShouldBeGreaterThan(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Category_filter_does_not_hide_uncategorised_sales_and_all_ticked_means_no_filter()
    {
        const string email = "categories@example.com";
        var (consumer, _) = await RegisterConfirmedAsync(email);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "alert-categories");
        (await consumer.PutAsync($"/api/v1/me/favourites/retailers/{retailerId}", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await OptInAsync(consumer, email);

        var categoryIds = (await consumer.GetFromJsonAsync<JsonArray>("/api/v1/categories"))!
            .Select(c => c!["id"]!.GetValue<string>()).ToList();
        var settings = (await consumer.GetFromJsonAsync<JsonNode>("/api/v1/me/alerts"))!["preferences"]!.AsObject();
        settings["categoryIds"] = new JsonArray(categoryIds.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray());
        settings["saleTypes"] = new JsonArray("seasonal", "midSeason", "clearance", "flash", "other");
        var saved = await (await consumer.PutAsJsonAsync("/api/v1/me/alerts", settings)).ReadJsonAsync(HttpStatusCode.OK);
        saved["preferences"]!["categoryIds"]!.AsArray().Count.ShouldBe(0);
        saved["preferences"]!["saleTypes"]!.AsArray().Count.ShouldBe(0);

        settings["categoryIds"] = new JsonArray(JsonValue.Create(categoryIds[0])); // one real filter
        (await consumer.PutAsJsonAsync("/api/v1/me/alerts", settings)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var before = Factory.Emails.To(email).Count;
        await PublishOnlineSaleAsync(admin, retailerId, "Alert Uncategorised Sale"); // no categories
        await RunJobsAsync();
        Factory.Emails.To(email).Count.ShouldBe(before + 1);
    }

    [Fact]
    public async Task Export_contains_the_users_data_and_deletion_keeps_only_de_linked_consents()
    {
        const string email = "leaver@example.com";
        var (consumer, userId) = await RegisterConfirmedAsync(email);
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var retailerId = await CreateRetailerAsync(admin, "alert-leaver");
        (await consumer.PutAsync($"/api/v1/me/favourites/retailers/{retailerId}", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await OptInAsync(consumer, email);

        var export = await consumer.GetAsync("/api/v1/me/export");
        export.Content.Headers.ContentDisposition!.FileName!.ShouldContain("offero-data-export.json");
        var data = JsonNode.Parse(await export.Content.ReadAsStringAsync())!;
        data["account"]!["email"]!.GetValue<string>().ShouldBe(email);
        data["favourites"]!["retailers"]![0]!["id"]!.GetValue<string>().ShouldBe(retailerId.ToString());
        data["consents"]!.AsArray().Count.ShouldBe(1);

        var wrong = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me") { Content = JsonContent.Create(new { password = "Nope-Nope-2026" }) };
        (await consumer.SendAsync(wrong)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var right = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me") { Content = JsonContent.Create(new { password = Password }) };
        (await consumer.SendAsync(right)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = await DbAsync(scope);
        (await db.Users.AnyAsync(u => u.Id == userId)).ShouldBeFalse();
        (await db.FavouriteRetailers.AnyAsync(f => f.UserId == userId)).ShouldBeFalse();
        var proof = await db.Consents.Where(c => c.SubjectId == userId).OrderBy(c => c.CreatedAt).ToListAsync();
        proof.Count.ShouldBe(2); // opt-in grant + withdrawal by deletion
        proof.ShouldAllBe(c => c.UserId == null);
        proof[^1].Source.ShouldBe(ConsentSource.AccountDeletion);
        proof.ShouldAllBe(c => c.IpHash == null || c.IpHash.Length == 64);

        var again = Factory.CreateClient();
        (await again.LoginAsync(email, Password)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Staff_cannot_delete_their_own_account_and_bad_unsubscribe_tokens_are_rejected()
    {
        var admin = await Factory.SignedInAsync(AdminEmail, AdminPassword);
        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me") { Content = JsonContent.Create(new { password = AdminPassword }) };
        (await admin.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var anonymous = Factory.CreateClient();
        (await anonymous.GetAsync("/api/v1/notifications/unsubscribe?token=AAAAAAAAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA"))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.PostAsync("/api/v1/notifications/unsubscribe?token=garbage", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync("/api/v1/me/favourites")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Favourites_need_existing_targets_and_alert_settings_are_validated()
    {
        var (consumer, _) = await RegisterConfirmedAsync("validate@example.com");

        (await consumer.PutAsync($"/api/v1/me/favourites/retailers/{Guid.NewGuid()}", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await consumer.PutAsync($"/api/v1/me/favourites/planets/{Guid.NewGuid()}", null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var settings = (await consumer.GetFromJsonAsync<JsonNode>("/api/v1/me/alerts"))!["preferences"]!.AsObject();
        settings["radiusKm"] = 500;
        settings["homePostcode"] = "1017";
        var problem = await (await consumer.PutAsJsonAsync("/api/v1/me/alerts", settings)).ReadJsonAsync(HttpStatusCode.BadRequest);
        problem["errors"]!["radiusKm"].ShouldNotBeNull();
        problem["errors"]!["homePostcode"].ShouldNotBeNull();

        // Alerts cannot be switched on without a confirmed opt-in: the grant only starts it.
        (await (await consumer.PostAsJsonAsync("/api/v1/me/consents/email-alerts", new { granted = true })).ReadJsonAsync(HttpStatusCode.OK))
            ["canReceive"]!.GetValue<bool>().ShouldBeFalse();
    }

    [Fact]
    public async Task Failed_sending_is_retried_later()
    {
        var (_, userId) = await RegisterConfirmedAsync("retry@example.com");
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<Offero.Application.Accounts.IAccountMailer>()
                .QueuePasswordResetAsync(userId, "token", CancellationToken.None);
        }

        Factory.Emails.Fail = true;
        try
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OutboxDispatchJob>().RunAsync(CancellationToken.None);
        }
        finally
        {
            Factory.Emails.Fail = false;
        }

        await using var check = Factory.Services.CreateAsyncScope();
        var row = await (await DbAsync(check)).Outbox.AsNoTracking()
            .Where(o => o.UserId == userId && o.Kind == NotificationKind.ResetPassword).SingleAsync();
        row.Status.ShouldBe(OutboxStatus.Pending);
        row.Attempts.ShouldBe(1);
        row.LastError.ShouldNotBeNull();
        row.ScheduledFor.ShouldBeGreaterThan(DateTimeOffset.UtcNow);
    }
}
