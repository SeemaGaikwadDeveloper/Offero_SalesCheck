namespace Offero.Api.IntegrationTests;

internal static class AdminDatabase
{
    /// <summary>
    /// A separate database (same PostGIS container) with the development staff accounts,
    /// so admin tests never change the catalogue data the search tests rely on.
    /// </summary>
    public static async Task<OfferoApiFactory> CreateFactoryAsync(PostGisFixture database)
    {
        var connectionString = await database.CreateDatabaseAsync("offero_admin_test");
        var factory = new OfferoApiFactory { ConnectionString = connectionString, MigrateOnStartup = true };
        _ = factory.Server; // migrations + staff seed (StaffSeed in appsettings.Development.json)
        return factory;
    }

    /// <summary>Like <see cref="CreateFactoryAsync"/>, with its own database and feed folder (import pipeline tests).</summary>
    public static async Task<OfferoApiFactory> CreateImportFactoryAsync(PostGisFixture database, string feedDirectory)
    {
        var connectionString = await database.CreateDatabaseAsync("offero_import_test");
        var factory = new OfferoApiFactory { ConnectionString = connectionString, MigrateOnStartup = true, FeedDirectory = feedDirectory };
        _ = factory.Server;
        return factory;
    }

    /// <summary>Migrated database with the development staff accounts, under the given name.</summary>
    public static async Task<OfferoApiFactory> CreateNamedFactoryAsync(PostGisFixture database, string name)
    {
        var factory = new OfferoApiFactory { ConnectionString = await database.CreateDatabaseAsync(name), MigrateOnStartup = true };
        _ = factory.Server;
        return factory;
    }
}
