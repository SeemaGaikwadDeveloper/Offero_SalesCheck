using System.Net;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class ReadinessWithDatabaseTests(PostGisFixture database)
{
    [Fact]
    public async Task Readiness_is_healthy_with_postgis_available()
    {
        var response = await database.Factory.CreateClient().GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        body.ShouldContain("\"postgis\":\"3.");
    }
}
