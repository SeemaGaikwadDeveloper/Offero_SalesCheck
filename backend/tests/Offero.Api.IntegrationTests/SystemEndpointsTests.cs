using System.Net;
using System.Net.Http.Json;

namespace Offero.Api.IntegrationTests;

public class SystemEndpointsTests(OfferoApiFactory factory) : IClassFixture<OfferoApiFactory>
{
    private sealed record SystemInfoResponse(string Brand, string Version, string Environment,
        string DefaultCity, string[] SupportedLocales, DateTimeOffset ServerTimeUtc);

    [Fact]
    public async Task Liveness_is_healthy_without_a_database()
    {
        var response = await factory.CreateClient().GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Healthy");
    }

    [Fact]
    public async Task Readiness_is_unhealthy_when_the_database_is_unreachable()
    {
        var response = await factory.CreateClient().GetAsync("/health/ready");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task System_info_returns_brand_and_locales()
    {
        var info = await factory.CreateClient().GetFromJsonAsync<SystemInfoResponse>("/api/v1/system/info");

        info.ShouldNotBeNull();
        info.Brand.ShouldBe("Offero");
        info.DefaultCity.ShouldBe("berlin");
        info.SupportedLocales.ShouldBe(new[] { "de", "en" }, ignoreOrder: false);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/system/info");

        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Headers.GetValues("X-Frame-Options").ShouldContain("DENY");
    }

    [Fact]
    public async Task OpenApi_document_is_served_in_development()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Offero API");
    }

    [Fact]
    public async Task Unknown_routes_return_problem_details()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/does-not-exist");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
