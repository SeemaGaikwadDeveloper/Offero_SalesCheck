using Microsoft.Extensions.DependencyInjection;
using Offero.Infrastructure.Persistence.Seed;

namespace Offero.Api.IntegrationTests;

[Collection(PostGisCollection.Name)]
[Trait("Category", "Docker")]
public class SampleDataSeedingTests(PostGisFixture database)
{
    [Fact]
    public async Task Sample_data_is_seeded_flagged_and_reseeding_is_idempotent()
    {
        var connectionString = await database.CreateDatabaseAsync("offero_sample_test");
        await using var factory = new OfferoApiFactory
        {
            ConnectionString = connectionString,
            MigrateOnStartup = true,
            SeedSampleData = true,
        };
        var client = factory.CreateClient();

        var first = await client.GetJsonAsync("/api/v1/sales?pageSize=50");

        // 10 sample sales: one announced for the future and one already ended are hidden.
        first["total"]!.GetValue<int>().ShouldBe(8);
        first["items"]!.AsArray().ShouldAllBe(i => i!["isSample"]!.GetValue<bool>());
        first["items"]!.AsArray().ShouldAllBe(i => i!["retailer"]!["name"] != null);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().ReseedAsync(CancellationToken.None);
        }

        var second = await client.GetJsonAsync("/api/v1/sales?pageSize=50");
        second["total"]!.GetValue<int>().ShouldBe(8);
    }
}
