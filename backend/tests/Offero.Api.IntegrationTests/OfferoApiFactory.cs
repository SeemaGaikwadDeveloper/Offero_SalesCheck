using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Offero.Application.Notifications;

namespace Offero.Api.IntegrationTests;

/// <summary>
/// API host for tests (Development environment, so OpenAPI is served).
/// By default the connection string points at a closed port and nothing touches a database.
/// </summary>
public class OfferoApiFactory : WebApplicationFactory<Program>
{
    public string ConnectionString { get; init; } =
        "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=1";

    public bool MigrateOnStartup { get; init; }

    public bool SeedSampleData { get; init; }

    /// <summary>Captures e-mails instead of sending them over SMTP.</summary>
    public FakeEmailSender Emails { get; } = new();

    /// <summary>Folder for file-based feeds; null keeps the bundled sample feeds.</summary>
    public string? FeedDirectory { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Postgres", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", MigrateOnStartup.ToString());
        builder.UseSetting("Offero:SeedSampleData", SeedSampleData.ToString());
        builder.UseSetting("Geocoding:NominatimEnabled", "false");
        builder.UseSetting("RateLimiting:PublicPermitsPerMinute", "100000");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "100000");
        // Secrets the real hosts get from .env / user secrets: test-only values.
        builder.UseSetting("Notifications:TokenSigningKey", "test-only-signing-key-0123456789abcdefghij");
        builder.UseSetting("StaffSeed:Users:0:Password", StaffClient.AdminPassword);  // admin@offero.local
        builder.UseSetting("StaffSeed:Users:1:Password", StaffClient.EditorPassword); // editor@offero.local
        // No Hangfire in tests: "run now" executes the import inline.
        builder.UseSetting("Jobs:Enabled", "false");
        if (FeedDirectory is not null)
        {
            builder.UseSetting("Imports:FeedDirectory", FeedDirectory);
        }
        builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<IEmailSender>(Emails)));
    }
}
