using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Offero.Application;
using Offero.Infrastructure.Identity;
using Offero.Infrastructure.Persistence.Migrations;
using Offero.Infrastructure.Persistence.Seed;

namespace Offero.Infrastructure.Persistence;

/// <summary>
/// Runs before the API starts listening: applies migrations, refuses sample data outside
/// Development, and (optionally) refreshes the fictional sample data set.
/// </summary>
internal sealed class DatabaseInitializer(
    IServiceProvider services,
    IOptions<DatabaseOptions> database,
    IOptions<OfferoOptions> offero,
    IHostEnvironment environment,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!database.Value.MigrateOnStartup && !offero.Value.SeedSampleData)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();

        if (database.Value.MigrateOnStartup)
        {
            await scope.ServiceProvider.GetRequiredService<SqlMigrator>().MigrateAsync(cancellationToken);
        }

        var db = scope.ServiceProvider.GetRequiredService<OfferoDbContext>();
        if (!environment.IsDevelopment())
        {
            var hasSample = await db.Retailers.AnyAsync(r => r.IsSample, cancellationToken)
                            || await db.Sales.AnyAsync(s => s.IsSample, cancellationToken);
            if (hasSample)
            {
                throw new InvalidOperationException(
                    $"Sample data found in a {environment.EnvironmentName} database. Sample data is for Development only.");
            }
            if (offero.Value.SeedSampleData)
            {
                logger.LogWarning("Offero:SeedSampleData is ignored outside Development");
            }
            return;
        }

        if (offero.Value.SeedSampleData)
        {
            await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().ReseedAsync(cancellationToken);
        }

        // Development staff accounts (StaffSeed:Users), only when the API host registered Identity.
        if (scope.ServiceProvider.GetService<StaffSeeder>() is { } staff)
        {
            await staff.SeedAsync();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
