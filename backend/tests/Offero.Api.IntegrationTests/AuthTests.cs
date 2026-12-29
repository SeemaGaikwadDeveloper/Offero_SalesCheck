using System.Net;
using System.Net.Http.Json;
using static Offero.Api.IntegrationTests.StaffClient;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class AuthTests(PostGisFixture database)
{
    private OfferoApiFactory Factory => database.AdminFactory;

    [Fact]
    public async Task Login_sets_a_cookie_and_me_returns_roles()
    {
        var client = await Factory.SignedInAsync(AdminEmail, AdminPassword);

        var me = await (await client.GetAsync("/api/v1/auth/me")).ReadJsonAsync(HttpStatusCode.OK);

        me["email"]!.GetValue<string>().ShouldBe(AdminEmail);
        me["roles"]!.AsArray().Select(r => r!.GetValue<string>()).ShouldContain("Admin");
    }

    [Fact]
    public async Task Wrong_password_is_rejected_without_revealing_the_account()
    {
        var client = Factory.CreateClient();

        var wrongPassword = await client.LoginAsync(EditorEmail, "not-the-password");
        var unknownUser = await client.LoginAsync("nobody@offero.local", "whatever-Password-1");

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownUser.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // Same message for both (the traceId differs per request by design).
        var wrongTitle = (await wrongPassword.ReadJsonAsync(HttpStatusCode.Unauthorized))["title"]!.GetValue<string>();
        var unknownTitle = (await unknownUser.ReadJsonAsync(HttpStatusCode.Unauthorized))["title"]!.GetValue<string>();
        wrongTitle.ShouldBe(unknownTitle);
    }

    [Fact]
    public async Task Me_is_unauthorized_when_anonymous() =>
        (await Factory.CreateClient().GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Login_without_antiforgery_token_is_rejected()
    {
        var response = await Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = AdminEmail, password = AdminPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("antiforgery");
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await Factory.SignedInAsync(EditorEmail, EditorPassword);

        (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_api_requires_a_staff_login() =>
        (await Factory.CreateClient().GetAsync("/api/v1/admin/sales")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Unsafe_admin_requests_need_the_antiforgery_header()
    {
        var client = await Factory.SignedInAsync(EditorEmail, EditorPassword);
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");

        var response = await client.PostAsJsonAsync("/api/v1/admin/brands", new { name = "X", slug = "x-brand" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
