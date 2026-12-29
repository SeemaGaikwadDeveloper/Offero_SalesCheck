using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Images;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Offero.Api.IntegrationTests;

/// <summary>
/// Starts PostgreSQL + PostGIS from the repo's own docker/postgres image (multi-arch), boots the
/// API once (which applies the SQL migrations) and inserts the <see cref="TestCatalogue"/>.
/// Requires a running Docker engine.
/// </summary>
public sealed class PostGisFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public OfferoApiFactory Factory { get; private set; } = null!;

    /// <summary>API over a separate database for admin/workflow tests.</summary>
    public OfferoApiFactory AdminFactory { get; private set; } = null!;

    /// <summary>API over a separate database whose feed folder is <see cref="FeedDirectory"/>, for import tests.</summary>
    public OfferoApiFactory ImportFactory { get; private set; } = null!;

    /// <summary>API over a separate database for account and e-mail alert tests.</summary>
    public OfferoApiFactory AccountFactory { get; private set; } = null!;

    /// <summary>Temporary folder the import tests write their CSV feeds into.</summary>
    public string FeedDirectory { get; } = Directory.CreateTempSubdirectory("offero-feeds-").FullName;

    public string ConnectionString => _container?.GetConnectionString()
        ?? throw new InvalidOperationException("Container not started.");

    public async Task InitializeAsync()
    {
        IFutureDockerImage image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(FindRepoDirectory("docker/postgres"))
            .WithDockerfile("Dockerfile")
            .WithName("offero/postgres-postgis:test")
            .WithCleanUp(false)
            .Build();
        await image.CreateAsync();

        _container = new PostgreSqlBuilder(image.FullName)
            .WithDatabase("offero_test")
            .Build();
        await _container.StartAsync();

        Factory = new OfferoApiFactory { ConnectionString = ConnectionString, MigrateOnStartup = true };
        _ = Factory.Server; // boots the host → DatabaseInitializer applies migrations
        await TestCatalogue.SeedAsync(Factory.Services);

        AdminFactory = await AdminDatabase.CreateFactoryAsync(this);
        ImportFactory = await AdminDatabase.CreateImportFactoryAsync(this, FeedDirectory);
        AccountFactory = await AdminDatabase.CreateNamedFactoryAsync(this, "offero_account_test");
    }

    /// <summary>Creates an empty extra database in the same container and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        if (AccountFactory is not null)
        {
            await AccountFactory.DisposeAsync();
        }
        if (ImportFactory is not null)
        {
            await ImportFactory.DisposeAsync();
        }
        if (AdminFactory is not null)
        {
            await AdminFactory.DisposeAsync();
        }
        try
        {
            Directory.Delete(FeedDirectory, recursive: true);
        }
        catch (IOException)
        {
            // temp folder; the OS cleans up
        }
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private static string FindRepoDirectory(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(Path.Combine(candidate, "Dockerfile")))
            {
                return candidate;
            }
        }
        throw new DirectoryNotFoundException($"Could not find '{relative}/Dockerfile' above {AppContext.BaseDirectory}.");
    }
}

[CollectionDefinition(Name)]
public sealed class PostGisCollection : ICollectionFixture<PostGisFixture>
{
    public const string Name = "PostGIS";
}
